// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { chmodSync, copyFileSync, cpSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { delimiter, join } from 'node:path';
import { test } from 'node:test';

const version = '1.2.3';
const commit = 'a'.repeat(40);
const good = {
    draft: true,
    signer: 'Cratis/cli/.github/workflows/publish-native.yml',
    selfHosted: false,
    assets: ['osx-arm64.tar.gz', 'osx-x64.tar.gz', 'linux-arm64.tar.gz', 'linux-x64.tar.gz', 'win-arm64.zip', 'win-x64.zip']
        .map((archive, index) => ({
            id: 100 + index, name: `cratis-${version}-${archive}`, state: 'uploaded', size: archive.length, bytes: archive,
            digest: index === 0 ? null : `sha256:${createHash('sha256').update(archive).digest('hex')}`
        }))
};
const extra = [...good.assets, { ...good.assets[0], name: 'extra.txt', id: 106 }];

function releaseEnvironment(context) {
    const dir = mkdtempSync(join(tmpdir(), 'release-asset-fixtures-'));
    context.after(() => rmSync(dir, { recursive: true, force: true }));
    copyFileSync(new URL('./fixtures/gh', import.meta.url), join(dir, 'gh'));
    chmodSync(join(dir, 'gh'), 0o755);
    const output = join(dir, 'output');
    writeFileSync(output, '');
    return {
        ...process.env,
        PATH: `${dir}${delimiter}${process.env.PATH}`,
        RUNNER_TEMP: dir,
        GITHUB_OUTPUT: output,
        CRATIS_RELEASE_VERSION: version,
        RELEASE_ID: '123',
        RELEASE_TAG: `v${version}`,
        RELEASED_TAG: `v${version}`,
        RELEASE_COMMIT: commit
    };
}

function withGate(context) {
    const env = releaseEnvironment(context);
    return (mode, fixture) => spawnSync(process.execPath, [join(import.meta.dirname, 'verify-release-assets.mjs'), mode], {
        encoding: 'utf8',
        env: { ...env, RELEASE_ID: mode === 'drafts' ? '' : '123', RELEASE_FIXTURE: JSON.stringify(fixture) }
    });
}

function accept(result) {
    assert.equal(result.status, 0, result.stderr);
}

function reject(result, diagnostic) {
    assert.equal(result.status, 1, result.stdout + result.stderr);
    assert.match(result.stderr, diagnostic);
}

for (const [scenario, includeExpectedName] of [
    ['attested under another name', false],
    ['attested under the expected name only for a different digest', true]
]) {
    test(`verification rejects a swapped-platform archive ${scenario}`, context => {
        const mac = good.assets[0];
        const linux = good.assets.find(asset => asset.name === `cratis-${version}-linux-x64.tar.gz`);
        const sha256 = createHash('sha256').update(mac.bytes).digest('hex');
        const attestationSubjects = [{ name: mac.name, digest: { sha256 } }];
        if (includeExpectedName) {
            attestationSubjects.push({ name: linux.name, digest: { sha256: linux.digest.slice('sha256:'.length) } });
        }
        const assets = good.assets.map(asset => asset === linux ? {
            ...asset, bytes: mac.bytes, size: mac.size, digest: `sha256:${sha256}`, attestationSubjects
        } : asset);
        reject(withGate(context)('verify', { ...good, assets }), /\[attestation-subject-mismatch\]/);
    });
}

test('verification fails closed when attestation output is not JSON', context => {
    const [first, ...rest] = good.assets;
    const assets = [{ ...first, attestationOutput: '{' }, ...rest];
    reject(withGate(context)('verify', { ...good, assets }), /\[invalid-attestation-output\]/);
});

test('verified archives pass promotion recheck and public read-back', context => {
    const gate = withGate(context);
    accept(gate('verify', good));
    const selected = { id: 123, draft: true, target_commitish: commit };
    accept(gate('recheck', { ...good, releasePages: [[selected]] }));
    accept(gate('public', { ...good, draft: false }));
});

const unrelatedReleases = [
    { id: 124, draft: false, target_commitish: commit },
    { id: 125, draft: true, target_commitish: 'b'.repeat(40) }
];

test('rerun allows public releases and drafts for another commit', context => {
    accept(withGate(context)('drafts', { releasePages: [unrelatedReleases] }));
});

const competing = new RegExp(`${commit}: 126\\b`);
for (const mode of ['drafts', 'recheck']) {
    for (const hasCompetitor of [false, true]) {
        test(`${mode} ${hasCompetitor ? 'finds a competing draft' : 'allows unrelated releases'} after a large public history`, context => {
            const gate = withGate(context);
            if (mode === 'recheck') accept(gate('verify', good));
            const lastPage = [...unrelatedReleases];
            if (mode === 'recheck') lastPage.push({ id: 123, draft: true, target_commitish: commit });
            if (hasCompetitor) lastPage.push({ id: 126, draft: true, target_commitish: commit });
            // 200 public release bodies alone exceed the old 1 MiB stdout limit.
            const result = gate(mode, { ...good, publicReleaseCount: 200, releasePages: [lastPage] });
            if (hasCompetitor) reject(result, competing);
            else accept(result);
        });
    }

    for (const [kind, target, diagnostic] of [
        ['commit SHA', commit, competing],
        ['branch name', 'release/maintenance+fix', competing],
        ['tag name', 'stable/v1.2.3#candidate', competing],
        ['unresolvable ref', 'deleted/ref', /\[unresolved-draft-target\].*\b126\b/]
    ]) {
        test(`${mode} rejects a competing draft targeting a ${kind}`, context => {
            const gate = withGate(context);
            if (mode === 'recheck') accept(gate('verify', good));
            const competitor = { id: 126, draft: true, target_commitish: target };
            reject(gate(mode, { ...good, releasePages: [unrelatedReleases, [competitor]] }), diagnostic);
        });
    }
}

for (const [kind, changes, diagnostic] of [
    ['non-zero exit', { releaseListingFailure: 'non-zero exit' }, /\[draft-listing-failed\]/],
    ['invalid JSON', { releaseListingFailure: 'invalid JSON' }, /\[invalid-draft-listing\]/],
    ['missing draft ID', { releasePages: [[{ draft: true, target_commitish: commit }]] }, /\[invalid-draft-listing\]/],
    ['missing draft target', { releasePages: [[{ id: 126, draft: true }]] }, /\[unresolved-draft-target\].*\b126\b/]
]) {
    test(`rerun fails closed when the release listing has ${kind}`, context => {
        reject(withGate(context)('drafts', { releasePages: [unrelatedReleases], ...changes }), diagnostic);
    });
}

for (const [name, changes, reason] of [
    ['missing archive', { assets: good.assets.slice(1) }, /\[missing-archive\]/],
    ['extra asset on a second page', { assets: extra }, /\[extra-asset\]/],
    ['wrong signer workflow', { signer: 'Cratis/cli/.github/workflows/build.yml' }, /wrong-signer-workflow/],
    ['self-hosted runner', { selfHosted: true }, /self-hosted-runner/]
]) {
    test(`rejects ${name} during verification`, context => {
        reject(withGate(context)('verify', { ...good, ...changes }), reason);
    });
}

for (const mode of ['recheck', 'public']) {
    for (const [name, override] of [
        ['replaced ID', { id: 106 }],
        ['changed size', { size: 1 }],
        ['changed advertised digest', { digest: `sha256:${'f'.repeat(64)}` }],
        ['changed bytes without an advertised digest', { bytes: 'x'.repeat(good.assets[0].size) }]
    ]) {
        test(`${mode} rejects ${name}`, context => {
            const gate = withGate(context);
            accept(gate('verify', good));
            const assets = [{ ...good.assets[0], ...override }, ...good.assets.slice(1)];
            reject(gate(mode, { ...good, draft: mode !== 'public', assets }), /\[asset-changed\]/);
        });
    }
}

test('public read-back rejects a draft', context => {
    const gate = withGate(context);
    accept(gate('verify', good));
    reject(gate('public', good), /is not public/);
});

// Run the shell bodies that Actions actually invokes, with no live write credentials.
const workflow = readFileSync(new URL('../workflows/publish.yml', import.meta.url), 'utf8');

function workflowSteps(job) {
    return workflow.split(`\n  ${job}:\n`)[1].split(/\n  [a-z][\w-]*:\n/, 1)[0].split(/\n {6}- name: /).slice(1);
}

function stepScript(step) {
    const [, value, body] = step.match(/^ {8}run: ([^\n]+)\n((?: {10}[^\n]*\n|\n)*)/m);
    return value.endsWith('|') ? body.replace(/^ {10}/gm, '') : value;
}

function bash(script, env) {
    return spawnSync('bash', ['-eo', 'pipefail', '-c', script], {
        encoding: 'utf8', cwd: new URL('../../', import.meta.url), env
    });
}

test('retry pushes symbols independently of packages already on NuGet', () => {
    const pushes = workflowSteps('publish').filter(step => step.includes('dotnet nuget push'));
    const dotnet = `dotnet() {
        [[ "$1 $2 $3" == 'nuget push --skip-duplicate' ]] || return 1
        [[ "$NUGET_API_KEY" == 'fixture-key' && "$*" != *"$NUGET_API_KEY"* ]] || return 1
        # NuGet skips both the upload and automatic symbol push for a duplicate .nupkg.
        case "$4" in *.nupkg) ;; *.snupkg) echo 'symbols uploaded' ;; *) return 1 ;; esac
    }`;
    const results = pushes.map(step => bash(`${dotnet}\n${stepScript(step)}`, {
        ...process.env,
        NUGET_OUTPUT: './Artifacts/NuGet',
        NUGET_API_KEY: step.includes('NUGET_API_KEY: ${{ steps.login.outputs.NUGET_API_KEY }}') ? 'fixture-key' : ''
    }));
    results.forEach(accept);
    assert.equal(results.map(result => result.stdout).join(''), 'symbols uploaded\n');
});

const packageIds = ['cratis.cli', 'cratis.environments'];
const urlsFor = packageVersion => packageIds.flatMap(packageId => [
    `https://api.nuget.org/v3-flatcontainer/${packageId}/${packageVersion}/${packageId}.nuspec`,
    `https://www.nuget.org/api/v2/symbolpackage/${packageId}/${packageVersion}`
]);
const nuGetUrls = urlsFor(version);
const [cliNuspec, cliSymbols, environmentsNuspec, environmentsSymbols] = nuGetUrls;
const manifest = ({ id = 'Cratis.Cli', packageVersion = version, commits = [commit] } = {}) =>
    `<package><metadata><id>${id}</id><version>${packageVersion}</version>${commits.map(sha => `<repository commit='${sha}'/>`).join('')}</metadata></package>`;
const wrongCommit = { commits: ['b'.repeat(40)] };
const symbolsWith = (entries) => ({ entries });
const symbolsManifest = changes => symbolsWith({ 'Cratis.Cli.nuspec': manifest(changes), 'lib/Cratis.Cli.pdb': 'pdb' });

// Runs a workflow step's script with nuget.org and the gh CLI replaced. responses overrides what a URL answers;
// every other package or symbol URL is listed and built from the release commit. Symbol packages are real archives.
function checkNuGet(step, env, responses = {}, github = {}, cwd = new URL('../../', import.meta.url)) {
    const fixture = String.raw`
        $ErrorActionPreference = 'Stop'
        $responses = ConvertFrom-Json -AsHashtable $env:NUGET_RESPONSES
        $github = ConvertFrom-Json -AsHashtable $env:GITHUB_FIXTURE
        function New-Archive($entries, $padding) {
          $stream = [IO.MemoryStream]::new()
          $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
          foreach ($name in $entries.Keys) {
            if (-not $entries[$name]) { $archive.CreateEntry($name).Open().Dispose(); continue }
            $writer = [IO.StreamWriter]::new($archive.CreateEntry($name).Open(), [Text.UTF8Encoding]::new($true))
            $writer.Write([string]$entries[$name])
            if ($name -clike '*.nuspec' -and $padding) { $writer.Write([string]::new(' ', $padding)) }
            $writer.Dispose()
          }
          $archive.Dispose()
          ,$stream.ToArray()
        }
        function Invoke-WebRequest($Uri, $MaximumRedirection, [switch]$SkipHttpErrorCheck, $ConnectionTimeoutSeconds, $OperationTimeoutSeconds) {
          if ($Uri -cnotmatch '^https://(api\.nuget\.org/v3-flatcontainer/(cratis\.cli|cratis\.environments)/[^/]+/\2\.nuspec|www\.nuget\.org/api/v2/symbolpackage/(cratis\.cli|cratis\.environments)/[^/]+)$') { throw "Unexpected URL: $Uri" }
          Write-Host "READ $Uri"
          $answer = if ($responses.ContainsKey($Uri)) { $responses[$Uri] } else { @{} }
          if ($answer.throws) { throw (New-Object $answer.throws) }
          $segments = ([uri]$Uri).Segments.TrimEnd('/')
          $package, $packageVersion = if ($Uri -clike '*/symbolpackage/*') { $segments[-2], $segments[-1] } else { $segments[-3], $segments[-2] }
          $id = if ($package -ceq 'cratis.cli') { 'Cratis.Cli' } else { 'Cratis.Environments' }
          $default = "<package><metadata><id>$id</id><version>$packageVersion</version><repository commit='${commit}'/></metadata></package>"
          $bytes = if ($answer.bytes) { $answer.bytes } else {
            New-Archive $(if ($answer.entries) { $answer.entries } else { @{ "$id.nuspec" = $default; "lib/net10.0/$id.pdb" = 'pdb' } }) $answer.padding
          }
          @{
            StatusCode = if ($answer.status) { $answer.status } else { 200 }
            Content = if ($answer.content) { $answer.content } else { $default }
            RawContentStream = [IO.MemoryStream]::new([byte[]]$bytes)
          }
        }
        function gh {
          $global:LASTEXITCODE = 0
          if ($args[1] -ceq 'repos/Cratis/cli/releases?per_page=100' -and $args -ccontains '--paginate') {
            if ($github.listingFails) { $global:LASTEXITCODE = 1 }
            $github.listing
          } elseif ($github.tags -and $github.tags.ContainsKey($args[1])) {
            $github.tags[$args[1]]
          } else {
            $global:LASTEXITCODE = 1
          }
        }
        function Start-Sleep { throw 'Unexpected retry.' }
    `;
    return spawnSync('pwsh', ['-NoLogo', '-NoProfile', '-NonInteractive', '-Command', `${fixture}\ntry {\n${stepScript(step)}\n} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }`], {
        encoding: 'utf8', cwd,
        env: { ...env, NUGET_RESPONSES: JSON.stringify(responses), GITHUB_FIXTURE: JSON.stringify(github) }
    });
}

// The publish job's workspace holds the release commit, which may lack the helper. Only what the job checks out
// from the workflow's own commit, after packing and before pushing, is there for the confirmation step.
function publishWorkspace(context) {
    const dir = mkdtempSync(join(tmpdir(), 'publish-workspace-'));
    context.after(() => rmSync(dir, { recursive: true, force: true }));
    const steps = workflowSteps('publish');
    const lastPack = steps.findLastIndex(step => step.includes('dotnet pack'));
    const firstPush = steps.findIndex(step => step.includes('dotnet nuget push'));
    for (const step of steps.slice(lastPack + 1, firstPush).filter(step => step.includes('ref: ${{ github.workflow_sha }}'))) {
        const [path, sparse] = ['path', 'sparse-checkout'].map(key => step.match(new RegExp(`^ {10}${key}: (.+)$`, 'm'))[1]);
        cpSync(join(import.meta.dirname, '../..', sparse), join(dir, path, sparse), { recursive: true });
    }
    return dir;
}

function checkAfterPush(context, responses) {
    const step = workflowSteps('publish').find(step => step.includes('RELEASE_COMMIT: ${{ needs.release.outputs.commit }}'));
    return checkNuGet(step, releaseEnvironment(context), responses, {}, publishWorkspace(context));
}

const reads = result => (result.stdout.match(/^READ .*$/gm) ?? []).map(line => line.slice('READ '.length)).sort();

const unlisted = { status: 404 };
const anyPackage = /Confirmed cratis/;
const environmentsPackage = /Confirmed cratis\.environments /;
const environmentsSymbolsConfirmed = /Confirmed symbols for cratis\.environments/;

for (const [scenario, responses, annotation, unconfirmed] of [
    ['lists nothing yet', Object.fromEntries(nuGetUrls.map(url => [url, unlisted])), /^::notice::/m, /Confirmed/],
    ['lists the symbols but neither package yet', { [cliNuspec]: unlisted, [environmentsNuspec]: unlisted }, /^::notice::/m, anyPackage],
    ['lists a package but not its symbols yet', { [environmentsSymbols]: unlisted }, /^::notice::/m, environmentsSymbolsConfirmed],
    ['answers a package with a server error', { [environmentsNuspec]: { status: 503 } }, /^::warning::/m, environmentsPackage],
    ['answers symbols with a server error', { [environmentsSymbols]: { status: 500 } }, /^::warning::/m, environmentsSymbolsConfirmed],
    ['times out', { [environmentsNuspec]: { throws: 'System.Threading.Tasks.TaskCanceledException' } }, /^::warning::/m, environmentsPackage],
    ['cannot be reached', { [environmentsSymbols]: { throws: 'System.Net.Http.HttpRequestException' } }, /^::warning::/m, environmentsSymbolsConfirmed]
]) {
    test(`after a push, the run passes without claiming confirmation when nuget.org ${scenario}`, context => {
        const result = checkAfterPush(context, responses);
        accept(result);
        assert.match(result.stdout, annotation);
        assert.doesNotMatch(result.stdout, unconfirmed);
    });
}

const corruptArchive = { bytes: [80, 75, 3, 4, ...Array(64).fill(7)] };

for (const [scenario, responses, diagnostic] of [
    ['was built from another commit', { [environmentsNuspec]: { content: manifest({ id: 'Cratis.Environments', ...wrongCommit }) } }, /commit .* does not match/],
    ['has another id', { [cliNuspec]: { content: manifest({ id: 'Cratis.Other' }) } }, /id .* does not match/],
    ['has another version', { [cliNuspec]: { content: manifest({ packageVersion: '1.2.2' }) } }, /version .* does not match/],
    ['has no repository element', { [cliNuspec]: { content: manifest({ commits: [] }) } }, /does not match/],
    ['has two repository elements', { [cliNuspec]: { content: manifest({ commits: [commit, commit] }) } }, /does not match/],
    ['has a manifest that is not XML', { [cliNuspec]: { content: '<package>' } }, /XmlDocument/],
    ['has symbols from another commit', { [cliSymbols]: symbolsManifest(wrongCommit) }, /commit for the symbols .* does not match/],
    ['has symbols from another commit before the package is listed', { [cliNuspec]: unlisted, [cliSymbols]: symbolsManifest(wrongCommit) }, /commit for the symbols .* does not match/],
    ['has symbols with another id', { [cliSymbols]: symbolsManifest({ id: 'Cratis.Other' }) }, /id for the symbols .* does not match/],
    ['has symbols with another version', { [cliSymbols]: symbolsManifest({ packageVersion: '1.2.2' }) }, /version for the symbols .* does not match/],
    ['has symbols without a root manifest', { [cliSymbols]: symbolsWith({ 'lib/Cratis.Cli.nuspec': manifest() }) }, /exactly one root manifest/],
    ['has symbols with two root manifests', { [cliSymbols]: symbolsWith({ 'Cratis.Cli.nuspec': manifest(), 'Other.nuspec': manifest() }) }, /exactly one root manifest/],
    ['has a symbol package without symbols', { [cliSymbols]: symbolsWith({ 'Cratis.Cli.nuspec': manifest() }) }, /does not contain cratis\.cli\.pdb/],
    ['has a symbol package with only other symbols', { [cliSymbols]: symbolsWith({ 'Cratis.Cli.nuspec': manifest(), 'lib/Other.pdb': 'pdb' }) }, /does not contain cratis\.cli\.pdb/],
    ['has a symbol package with an empty symbol file', { [cliSymbols]: symbolsWith({ 'Cratis.Cli.nuspec': manifest(), 'lib/Cratis.Cli.pdb': '' }) }, /does not contain cratis\.cli\.pdb/],
    ['has symbols with an oversized manifest', { [cliSymbols]: { padding: 1024 * 1024 } }, /larger than expected/],
    ['serves symbols that are not an archive', { [cliSymbols]: { bytes: [60, 104, 116, 109] } }, /not a package archive/],
    ['serves a corrupt symbol archive', { [cliSymbols]: corruptArchive }, /not a package archive/],
    ['refuses the symbols request', { [cliSymbols]: { status: 403 } }, /HTTP 403/],
    ['redirects the manifest request', { [cliNuspec]: { throws: 'System.InvalidOperationException' } }, /not valid/]
]) {
    test(`after a push, the run fails when a listed package ${scenario}`, context => {
        const result = checkAfterPush(context, responses);
        assert.equal(result.status, 1, result.stdout + result.stderr);
        assert.match(result.stderr, diagnostic);
    });
}

const scheduledStep = readFileSync(new URL('../workflows/confirm-nuget-publication.yml', import.meta.url), 'utf8')
    .split(/\n {6}- name: /).find(step => step.includes('confirm-nuget.ps1'));
const hours = 60 * 60 * 1000;
const release = (tag, age = 4 * hours, changes = {}) => JSON.stringify({
    tag_name: tag, draft: false, published_at: new Date(Date.now() - age).toISOString(), ...changes
});
const tagPath = tag => `repos/Cratis/cli/commits/tags%2F${encodeURIComponent(tag)}`;
const tags = (...names) => Object.fromEntries(names.map(tag => [tagPath(tag), commit]));

function checkScheduled(context, github, responses) {
    return checkNuGet(scheduledStep, releaseEnvironment(context), responses, github);
}

for (const [scenario, response] of [
    ['a package is missing', { url: cliNuspec, status: 404 }],
    ['symbols are missing', { url: cliSymbols, status: 404 }],
    ['a package was built from another commit', { url: cliNuspec, content: manifest(wrongCommit) }],
    ['symbols were built from another commit', { url: cliSymbols, ...symbolsManifest(wrongCommit) }],
    ['a symbol package has no symbols', { url: cliSymbols, ...symbolsWith({ 'Cratis.Cli.nuspec': manifest() }) }],
    ['a symbol archive is corrupt', { url: cliSymbols, ...corruptArchive }],
    ['nuget.org answers with a server error', { url: cliNuspec, status: 503 }],
    ['nuget.org times out', { url: cliSymbols, throws: 'System.Threading.Tasks.TaskCanceledException' }]
]) {
    test(`the scheduled confirmation checks everything and then fails when ${scenario}`, context => {
        const { url, ...answer } = response;
        const result = checkScheduled(context, {
            listing: [release('v1.2.3'), release('v1.2.2')], tags: tags('v1.2.3', 'v1.2.2')
        }, { [url]: answer });
        assert.equal(result.status, 1, result.stdout + result.stderr);
        assert.deepEqual(result.stdout.match(/^::error::\S+ \S+/gm), ['::error::cratis.cli 1.2.3']);
        for (const other of [environmentsNuspec, environmentsSymbols, ...urlsFor('1.2.2')]) {
            assert.ok(reads(result).includes(other), `Not checked: ${other}`);
        }
    });
}

test('the scheduled confirmation checks only releases published between 3 hours and 7 days ago', context => {
    const minute = 60 * 1000;
    const listing = [
        release('v1.0.1', 3 * hours - minute),
        release('v1.0.2', 3 * hours + minute),
        release('v1.0.3-rc.1', 7 * 24 * hours - minute, { prerelease: true }),
        release('v1.0.4', 7 * 24 * hours + minute),
        release('v1.0.5', 4 * hours, { draft: true, published_at: null })
    ];
    const result = checkScheduled(context, { listing, tags: tags('v1.0.2', 'v1.0.3-rc.1') });
    accept(result);
    assert.deepEqual(reads(result), [...urlsFor('1.0.2'), ...urlsFor('1.0.3-rc.1')].sort());
});

test('the scheduled confirmation compares packages with the commit of the release tag', context => {
    const result = checkScheduled(context, {
        listing: [release('v1.2.3', 4 * hours, { target_commitish: commit })], tags: { [tagPath('v1.2.3')]: 'b'.repeat(40) }
    });
    assert.equal(result.status, 1, result.stdout + result.stderr);
    assert.match(result.stdout, /^::error::cratis\.environments 1\.2\.3 /m);
});

test('the scheduled confirmation fails on an unresolved tag after checking the other releases', context => {
    const result = checkScheduled(context, { listing: [release('v1.2.3'), release('v1.2.2')], tags: tags('v1.2.2') });
    assert.equal(result.status, 1, result.stdout + result.stderr);
    assert.match(result.stdout, /^::error::Release v1\.2\.3 /m);
    assert.deepEqual(reads(result), urlsFor('1.2.2').sort());
});

for (const [scenario, github] of [
    ['the listing request fails', { listingFails: true, listing: [] }],
    ['a later page fails', { listingFails: true, listing: [release('v1.2.3')], tags: tags('v1.2.3') }],
    ['the listing is empty', { listing: [] }],
    ['the listing is not JSON', { listing: ['{'] }],
    ['a release has no draft status', { listing: [release('v1.2.3', 4 * hours, { draft: null })] }],
    ['a release has no publication time', { listing: [release('v1.2.3', 4 * hours, { published_at: null })] }]
]) {
    test(`the scheduled confirmation fails when ${scenario}`, context => {
        const result = checkScheduled(context, github);
        assert.equal(result.status, 1, result.stdout + result.stderr);
        assert.deepEqual(reads(result), []);
    });
}

test('the scheduled confirmation reports and passes a history with no release due', context => {
    const result = checkScheduled(context, { listing: [release('v1.2.3', hours), release('v1.2.2', 8 * 24 * hours)] });
    accept(result);
    assert.match(result.stdout, /\b2\b.*\b0\b/);
    assert.deepEqual(reads(result), []);
});

for (const [scenario, unavailable] of [['both packages and symbols', ''], ['missing package', cliNuspec], ['missing symbols', environmentsSymbols]]) {
    test(`already-released rerun checks NuGet: ${scenario}`, context => {
        const env = { ...releaseEnvironment(context), RELEASE_FIXTURE: '{}' };
        const steps = workflowSteps('release');
        const drafts = steps.find(step => step.includes('verify-release-assets.mjs drafts'));
        accept(bash(stepScript(drafts), env));
        const confirmation = steps.find(step => step.includes('id: confirm-nuget'));
        if (confirmation) assert.equal(confirmation.match(/^ {8}if: (.+)$/m)?.[1], drafts.match(/^ {8}if: (.+)$/m)?.[1]);
        const result = confirmation ? checkNuGet(confirmation, {
            ...env, RELEASE_COMMIT: readFileSync(env.GITHUB_OUTPUT, 'utf8').match(/^commit=([a-f0-9]{40})$/m)?.[1] ?? ''
        }, unavailable ? { [unavailable]: { status: 404 } } : {}) : { status: 0, stdout: '', stderr: '' };
        if (unavailable) {
            reject(result, /HTTP 404/);
            assert.match(result.stdout, /Re-run failed jobs/);
        } else {
            accept(result);
            assert.deepEqual(reads(result), [...nuGetUrls].sort());
        }
    });
}

test('a lost finalize response diagnoses the public release without allowing downstream publishing', context => {
    const env = { ...releaseEnvironment(context), RELEASE_FIXTURE: JSON.stringify({ draft: false }), FINALIZE_STATUS: 'failure' };
    const readBack = workflowSteps('publish-release').find(step => step.includes('id: public'));
    // Without an explicit status check, Actions skips the read-back after a failed finalize.
    const result = readBack.includes('if: always()') ? bash(stepScript(readBack), env) : { status: 1, stdout: '', stderr: '' };
    reject(result, /\[release-public-after-failed-finalize\]/);
    assert.equal(readFileSync(env.GITHUB_OUTPUT, 'utf8'), '');
});
