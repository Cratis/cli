// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.Packages;

/// <summary>
/// One template discovered inside an acquired package: its parsed manifest and the directory holding
/// its source files.
/// </summary>
/// <param name="Manifest">The parsed manifest.</param>
/// <param name="Directory">The template's root directory — the one containing .template.config.</param>
public record DiscoveredTemplate(TemplateConfig Manifest, string Directory);

/// <summary>
/// Acquires template packages into the CLI's own template store and discovers templates in them, by
/// scanning for <c language="csharp">.template.config/template.json</c> at any depth. The store is isolated from the
/// dotnet template store — nothing here reads or writes <c language="csharp">~/.dotnet</c>. Cached packages resolve offline.
/// </summary>
/// <param name="storeRoot">The root directory packages are cached under.</param>
/// <param name="client">The NuGet client to acquire packages with.</param>
public class TemplatePackageStore(string storeRoot, NuGetClient? client = null)
{
    readonly NuGetClient _client = client ?? new NuGetClient();
    readonly PackageStorePath _paths = new(new DirectoryInfo(storeRoot));

    /// <summary>
    /// Gets the root directory packages are cached under.
    /// </summary>
    public string StoreRoot { get; } = storeRoot;

    /// <summary>
    /// Discovers every template in a package directory by scanning for .template.config/template.json
    /// at any depth, so packages produced for any language work identically.
    /// </summary>
    /// <param name="packageRoot">The package root directory.</param>
    /// <returns>The discovered templates.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public static IReadOnlyList<DiscoveredTemplate> DiscoverTemplates(string packageRoot)
    {
        var templates = new List<DiscoveredTemplate>();
        foreach (var manifestPath in Directory.EnumerateFiles(
                     packageRoot,
                     "template.json",
                     SearchOption.AllDirectories)
                     .Where(path => Path.GetFileName(Path.GetDirectoryName(path)) == ".template.config"))
        {
            var manifest = TemplateConfigParser.ParseFile(manifestPath);
            templates.Add(new DiscoveredTemplate(manifest, Path.GetDirectoryName(Path.GetDirectoryName(manifestPath))!));
        }

        if (templates.Count == 0)
        {
            throw new TemplatePackageAcquisitionError(
                $"no templates found under '{packageRoot}' — packages are scanned for .template.config/template.json at any depth.");
        }
        return templates;
    }

    /// <summary>
    /// Lists the valid, complete versions and directories acquired from a feed whose cache trees are safe to reuse.
    /// Only packages recorded as acquired from the same feed identity are listed.
    /// </summary>
    /// <param name="feed">The feed the packages were acquired from.</param>
    /// <param name="packageId">The package id.</param>
    /// <returns>The version-to-directory map, empty for an absent, invalid, unsafe or differently-sourced package cache.</returns>
    public IReadOnlyDictionary<string, string> AcquiredPackages(NuGetFeed feed, string packageId)
    {
        try
        {
            PackageVersion.ValidateId(packageId);
            var scope = FeedIdentity.ScopeOf(feed);
            var identity = FeedIdentity.Of(feed);
            var directory = _paths.Child(Path.Combine(scope, packageId));
            return Directory.Exists(directory)
                ? Directory.EnumerateDirectories(directory)
                    .Where(path => PackageVersion.IsValid(Path.GetFileName(path)) && new PackageAcquisition(_paths).IsComplete(new DirectoryInfo(path), identity))
                    .ToDictionary(path => Path.GetFileName(path), path => Path.Combine(StoreRoot, scope, packageId, Path.GetFileName(path)))
                : [];
        }
        catch (TemplatePackageAcquisitionError)
        {
            return new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// Lists acquired packages without a feed scope. Packages are cached per feed, so nothing is ever reported.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <returns>An empty map.</returns>
    [Obsolete("Packages are cached per feed; use AcquiredPackages(NuGetFeed, string).")]
    public IReadOnlyDictionary<string, string> AcquiredPackages(string packageId) =>
        new Dictionary<string, string>();

    /// <summary>
    /// Acquires a package from a feed into the store, or resolves an already-cached copy. Local
    /// folder feeds resolve directly from their .nupkg files.
    /// </summary>
    /// <param name="feed">The feed to download from.</param>
    /// <param name="packageId">The package id.</param>
    /// <param name="version">The exact version.</param>
    /// <returns>The directory the package is extracted into.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public async Task<string> Acquire(NuGetFeed feed, string packageId, string version)
    {
        PackageVersion.ValidateId(packageId);
        PackageVersion.Validate(version);
        var scope = FeedIdentity.ScopeOf(feed);
        var packageRoot = _paths.Child(Path.Combine(scope, packageId, version));
        await new PackageAcquisition(_paths).Acquire(
            new DirectoryInfo(packageRoot),
            () => NuGetClient.IsLocalFolder(feed)
                ? Task.FromResult(NuGetClient.OpenLocalPackage(feed, packageId, version))
                : _client.DownloadPackage(feed, packageId, version),
            feedIdentity: FeedIdentity.Of(feed));
        return Path.Combine(StoreRoot, scope, packageId, version);
    }

    /// <summary>
    /// Installs a local .nupkg file or an already-unpacked package directory into the store.
    /// </summary>
    /// <param name="path">Path to a .nupkg file or a package directory.</param>
    /// <returns>The directory the package is available under.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public string InstallLocal(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (Directory.Exists(fullPath))
        {
            return fullPath;
        }

        if (!File.Exists(fullPath) || !fullPath.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase))
        {
            throw new TemplatePackageAcquisitionError($"'{path}' is neither a directory nor a .nupkg file.");
        }

        var packageId = Path.GetFileNameWithoutExtension(fullPath);
        if (!PackageStorePath.IsSafeLocalName(new FileInfo(fullPath))) throw new TemplatePackageAcquisitionError("invalid local package name.");
        var packageRoot = _paths.Child(Path.Combine("local", packageId));
        new PackageAcquisition(_paths).Acquire(new DirectoryInfo(packageRoot), () => Task.FromResult<Stream>(File.OpenRead(fullPath)), replace: true).GetAwaiter().GetResult();
        return Path.Combine(StoreRoot, "local", packageId);
    }

    /// <summary>
    /// Resolves the version of a package that satisfies the catalogue constraint, preferring versions cached from the same
    /// feed so a package resolves offline from that feed's cache only. Local folder feeds resolve from their .nupkg file names.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <param name="versionPrefix">The version constraint — an exact version, a prefix, or * for latest.</param>
    /// <returns>The resolved version.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public async Task<string> ResolveVersion(NuGetFeed feed, string packageId, string versionPrefix)
    {
        PackageVersion.ValidateId(packageId);
        if (versionPrefix != "*")
        {
            PackageVersion.Validate(versionPrefix);
            return versionPrefix;
        }

        var cached = AcquiredPackages(feed, packageId).Keys.ToArray();
        var stable = cached.Where(version => !PackageVersion.IsPrerelease(version)).ToArray();
        if (stable.Length > 0) return PackageVersion.SelectLatest(stable, preserveSpelling: true);
        if (cached.Length == 0) return await _client.GetLatestVersion(feed, packageId);
        var offline = PackageVersion.SelectLatest(cached, preserveSpelling: true);
        try
        {
            if (NuGetClient.IsLocalFolder(feed) && !Directory.Exists(feed.Url)) return offline;
            return await _client.GetLatestVersion(feed, packageId);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or IOException)
        {
            return offline;
        }
    }
}
