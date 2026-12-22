# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

# Confirms that nuget.org serves both packages and their symbols, built from the release commit.
# PowerShell rather than Node, because Node has no built-in XML parser for the package manifest.
#
#   AlreadyReleased  One attempt for CRATIS_RELEASE_VERSION at RELEASE_COMMIT. Anything missing fails.
#   AfterPush        One attempt for the same. A version nuget.org does not list yet, or a transient error,
#                    passes unconfirmed; the scheduled run is the authority.
#   Scheduled        Every release published more than 3 hours and less than 7 days ago. Anything missing fails.
param(
    [Parameter(Mandatory)]
    [ValidateSet('AlreadyReleased', 'AfterPush', 'Scheduled')]
    [string]$Mode
)

$ErrorActionPreference = 'Stop'
$packages = 'cratis.cli', 'cratis.environments'
$repository = 'Cratis/cli'
# Far above the real symbol packages (under 1 MB) and manifests (under 2 KB).
$maximumSymbolsBytes = 50MB
$maximumManifestBytes = 1MB

# A status of 0 means that no response arrived. Only AfterPush tolerates that.
function Get-NuGetArtifact($uri, $redirects) {
    try {
        Invoke-WebRequest -Uri $uri -MaximumRedirection $redirects -SkipHttpErrorCheck -ConnectionTimeoutSeconds 20 -OperationTimeoutSeconds 20
    } catch {
        $exception = $_.Exception
        $transient = $exception -is [System.Net.Http.HttpRequestException] -or $exception -is [System.OperationCanceledException] -or
            $exception -is [System.TimeoutException] -or $exception -is [System.IO.IOException]
        if ($Mode -cne 'AfterPush' -or -not $transient) { throw }
        @{ StatusCode = 0 }
    }
}

# True when the artifact can be inspected, false when AfterPush leaves it to the scheduled run; otherwise throws.
function Test-NuGetResponse($response, $artifact, $failure) {
    $status = [int]$response.StatusCode
    if ($status -eq 200) { return $true }
    if ($Mode -ceq 'AfterPush') {
        if ($status -eq 404) {
            Write-Host "::notice::nuget.org does not list $artifact yet. The scheduled NuGet confirmation will check it later."
            return $false
        }
        if ($status -in 0, 408, 429 -or $status -ge 500) {
            Write-Host "::warning::Unconfirmed: nuget.org gave no usable answer for $artifact (HTTP $status). The scheduled NuGet confirmation will check it later."
            return $false
        }
    }
    throw "$failure (HTTP $status)."
}

# The same check for the package manifest and the one inside the symbol package.
function Test-NuGetManifest([xml]$manifest, $source, $package, $version, $commit) {
    $metadata = "/*[local-name()='package']/*[local-name()='metadata']"
    $ids = $manifest.SelectNodes("$metadata/*[local-name()='id']")
    if ($ids.Count -ne 1 -or $ids[0].InnerText -ne $package) { throw "The package id for $source does not match $package." }
    $versions = $manifest.SelectNodes("$metadata/*[local-name()='version']")
    if ($versions.Count -ne 1 -or $versions[0].InnerText -ne $version) { throw "The package version for $source does not match $version." }
    $repositories = $manifest.SelectNodes("$metadata/*[local-name()='repository']")
    if ($repositories.Count -ne 1 -or $repositories[0].GetAttribute('commit') -cne $commit) {
        throw "The repository commit for $source does not match $commit."
    }
}

# Opens the downloaded symbol package in memory, requires the package's own symbols and returns its only root manifest.
function Read-SymbolsManifest($stream, $source, $package) {
    if ($stream.Length -gt $maximumSymbolsBytes) { throw "The symbol download for $source is larger than expected." }
    try {
        $archive = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Read)
        $manifests = @($archive.Entries | Where-Object { $_.FullName -notmatch '[\\/]' -and $_.FullName -like '*.nuspec' })
        $symbols = @($archive.Entries | Where-Object { $_.Name -eq "$package.pdb" -and $_.Length -gt 0 })
        if ($manifests.Count -eq 1) {
            # Read at most one byte past the limit, whatever size the archive claims.
            $buffer = [byte[]]::new($maximumManifestBytes + 1)
            $content = $manifests[0].Open()
            $length = 0
            while (($read = $content.Read($buffer, $length, $buffer.Length - $length)) -gt 0) { $length += $read }
        }
    } catch {
        throw "The symbol download for $source is not a package archive."
    }
    if ($manifests.Count -ne 1) { throw "The symbol package for $source does not have exactly one root manifest." }
    if (-not $symbols) { throw "The symbol package for $source does not contain $package.pdb." }
    if ($length -gt $maximumManifestBytes) { throw "The symbol package manifest for $source is larger than expected." }
    $document = [System.Xml.XmlDocument]::new()
    $document.Load([System.IO.MemoryStream]::new($buffer, 0, $length))
    $document
}

function Confirm-NuGetPackage($package, $version, $commit) {
    $version = "$version".ToLowerInvariant()
    if ($version -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9a-z.-]+)?$' -or $commit -cnotmatch '^[0-9a-f]{40}$') {
        throw 'Expected a release version and commit before checking NuGet packages.'
    }
    $source = "$package $version on nuget.org"
    $response = Get-NuGetArtifact "https://api.nuget.org/v3-flatcontainer/$package/$version/$package.nuspec" 0
    if (Test-NuGetResponse $response "$package $version" "Could not confirm the repository commit for $source") {
        Test-NuGetManifest $response.Content $source $package $version $commit
        Write-Host "Confirmed $package $version at the release commit."
    }

    # AfterPush inspects listed symbols even when the package manifest is not listed yet.
    # GET follows nuget.org's redirect to the .snupkg on its CDN. HEAD returns 404 even when it exists.
    $symbols = Get-NuGetArtifact "https://www.nuget.org/api/v2/symbolpackage/$package/$version" 1
    if (Test-NuGetResponse $symbols "the symbols for $package $version" "Could not confirm symbols for $source") {
        $manifest = Read-SymbolsManifest $symbols.RawContentStream $source $package
        Test-NuGetManifest $manifest "the symbols of $source" $package $version $commit
        Write-Host "Confirmed symbols for $package $version."
    }
}

# The tags of the releases that are due. Every page is read: the listing is not ordered by publication time.
function Get-DueReleaseTag {
    $lines = @(gh api "repos/$repository/releases?per_page=100" --paginate --jq '.[] | {tag_name, draft, published_at}')
    if ($LASTEXITCODE -ne 0) { throw 'Could not list the GitHub releases.' }
    if (-not $lines) { throw 'The GitHub release listing is empty, although this repository has releases.' }
    $now = [DateTime]::UtcNow
    $due = foreach ($line in $lines) {
        $release = ConvertFrom-Json $line
        if ($release.draft -isnot [bool]) { throw 'The GitHub release listing has a release without a draft status.' }
        if ($release.draft) { continue }
        if ($release.tag_name -isnot [string] -or -not $release.tag_name -or $release.published_at -isnot [DateTime]) {
            throw 'The GitHub release listing has a published release without a tag or publication time.'
        }
        $age = $now - $release.published_at.ToUniversalTime()
        if ($age -gt [TimeSpan]::FromHours(3) -and $age -lt [TimeSpan]::FromDays(7)) { $release.tag_name }
    }
    $due = @($due | Select-Object -Unique)
    Write-Host "Read $($lines.Count) releases; $($due.Count) due for confirmation."
    $due
}

# The commits endpoint follows annotated tags. A release's target_commitish may be a branch that has moved.
function Resolve-TagCommit($tag) {
    $sha = gh api "repos/$repository/commits/$([Uri]::EscapeDataString("tags/$tag"))" --jq .sha
    if ($LASTEXITCODE -ne 0 -or "$sha" -cnotmatch '^[0-9a-f]{40}$') { throw "Could not resolve the commit for tag $tag." }
    "$sha"
}

function Write-Failure($subject, $message, $repair) {
    Write-Host "::error::$subject could not be confirmed: $($message -replace '[\r\n]+', ' ') $repair"
}

function Confirm-RecentRelease {
    $tags = @(Get-DueReleaseTag)
    if (-not $tags) {
        Write-Host 'No release was published more than 3 hours and less than 7 days ago; nothing to confirm.'
        return
    }
    $failed = 0
    foreach ($tag in $tags) {
        try {
            if ($tag -cnotmatch '^v') { throw "Expected a v-prefixed release tag, not $tag." }
            $commit = Resolve-TagCommit $tag
        } catch {
            Write-Failure "Release $tag" $_.Exception.Message 'Check the release and its tag, then run this workflow again.'
            $failed++
            continue
        }
        $version = $tag.Substring(1)
        foreach ($package in $packages) {
            try {
                Confirm-NuGetPackage $package $version $commit
            } catch {
                Write-Failure "$package $version" $_.Exception.Message "To repair: investigate any commit mismatch; if artifacts are missing, build and pack at the exact release tag $tag with the release's notes, push the missing .nupkg and .snupkg files with --skip-duplicate, then run this workflow again."
                $failed++
            }
        }
    }
    if ($failed) { throw "NuGet publication could not be confirmed ($failed failure(s))." }
}

if ($Mode -ceq 'Scheduled') {
    Confirm-RecentRelease
    return
}

try {
    foreach ($package in $packages) {
        Confirm-NuGetPackage $package $env:CRATIS_RELEASE_VERSION $env:RELEASE_COMMIT
    }
} catch {
    if ($Mode -ceq 'AlreadyReleased') {
        Write-Host "::error::The GitHub release is already public, but NuGet publication could not be confirmed. Use 'Re-run failed jobs' on the original publish run if it has the release decision. Otherwise, investigate any commit mismatch; if artifacts are missing, build and pack at the exact release tag with the release's notes, push the missing .nupkg and .snupkg files with --skip-duplicate, then re-run this verification."
    }
    throw
}
