// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Cratis.Templating.Packages;

/// <summary>
/// A minimal NuGet v3 client: resolves the flat-container resource from a feed's service index, lists
/// versions, downloads packages and resolves the latest stable version — no dependency on
/// <c language="csharp">NuGet.Protocol</c> and no <c language="csharp">dotnet</c> involvement.
/// </summary>
public class NuGetClient
{
    static readonly HttpClient _defaultAuthenticatedClient = CreateAuthenticatedClient(new SocketsHttpHandler(), disposeHandler: true);
    readonly HttpClient _client;
    readonly HttpClient _authenticatedClient;

    /// <summary>
    /// Initializes a new instance of the <see cref="NuGetClient"/> class.
    /// </summary>
    /// <remarks>Credentialed same-origin requests use the internal HTTP client, which does not follow redirects.</remarks>
    /// <param name="client">The HTTP client to use for requests without feed credentials.</param>
    public NuGetClient(HttpClient? client = null)
        : this(client, authenticatedHandler: null)
    {
    }

    internal NuGetClient(HttpClient? client, SocketsHttpHandler? authenticatedHandler)
    {
        _client = client ?? new HttpClient();
        _client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("cratis-cli", "1.0"));
        _authenticatedClient = authenticatedHandler is null
            ? _defaultAuthenticatedClient
            : CreateAuthenticatedClient(authenticatedHandler, disposeHandler: false);
    }

    /// <summary>
    /// Determines whether a feed URL points at a local folder rather than an HTTP service.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <returns>True when the feed is a local folder.</returns>
    public static bool IsLocalFolder(NuGetFeed feed) =>
        !feed.Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        && !feed.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Lists the package files for a package id available in a local folder feed.
    /// </summary>
    /// <param name="feed">The local folder feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <returns>Available versions from the file names, or null when the feed does not carry the package.</returns>
    public static IReadOnlyList<string>? GetLocalVersions(NuGetFeed feed, string packageId)
    {
        PackageVersion.ValidateId(packageId);
        var directory = new DirectoryInfo(feed.Url);
        if (!directory.Exists)
        {
            return null;
        }

        var prefix = $"{packageId}.";
        var versions = directory.GetFiles("*.nupkg")
            .Select(file => file.Name)
            .Where(name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && name.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase))
            .Select(name => name[prefix.Length..^6])
            .Where(PackageVersion.IsValid)
            .ToArray();
        return versions.Length > 0 ? versions : null;
    }

    /// <summary>
    /// Resolves the latest version in a local feed, preferring stable versions and preserving the full token.
    /// </summary>
    /// <param name="feed">The local feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <returns>The selected version, or null when the feed has no matching valid package.</returns>
    public static string? GetLatestLocalVersion(NuGetFeed feed, string packageId)
    {
        var versions = GetLocalVersions(feed, packageId);
        return versions is null ? null : PackageVersion.SelectLatest(versions);
    }

    /// <summary>
    /// Opens the nupkg file for a package in a local folder feed.
    /// </summary>
    /// <param name="feed">The local folder feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <param name="version">The exact version.</param>
    /// <returns>A stream over the nupkg file.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public static Stream OpenLocalPackage(NuGetFeed feed, string packageId, string version)
    {
        PackageVersion.ValidateId(packageId);
        PackageVersion.Validate(version);
        var path = Path.Combine(feed.Url, $"{packageId}.{version}.nupkg");
        if (!File.Exists(path))
        {
            throw new TemplatePackageAcquisitionError(
                $"package '{packageId}' {version} was not found in local feed {DescribeFeed(feed)}.");
        }
        return File.OpenRead(path);
    }

    /// <summary>
    /// Extracts a nupkg stream into a directory, ignoring package metadata entries.
    /// </summary>
    /// <param name="package">The nupkg stream.</param>
    /// <param name="targetDirectory">The directory to extract into.</param>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public static void ExtractNupkg(Stream package, string targetDirectory)
    {
        using var archive = new ZipArchive(package, ZipArchiveMode.Read);
        PackageStorePath.RefuseLinkedRoot(new DirectoryInfo(targetDirectory));
        var target = new PackageStorePath(new DirectoryInfo(targetDirectory));
        var entries = target.Entries(archive);
        target.Check(new DirectoryInfo(target.Root));
        Directory.CreateDirectory(target.Root);
        foreach (var entry in entries.Where(entry => !entry.Directory && !IsMetadata(entry.Entry)))
        {
            target.Check(new FileInfo(entry.Target));
            Directory.CreateDirectory(Path.GetDirectoryName(entry.Target)!);
            target.Check(new FileInfo(entry.Target));
            entry.Entry.ExtractToFile(entry.Target, overwrite: true);
        }
    }

    /// <summary>
    /// Lists the available versions of a package from a feed, or null when the feed does not carry it.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <returns>The available versions, or null when not found.</returns>
    /// <exception cref="TemplateFeedRefusedError">Thrown when the feed request is refused.</exception>
    public async Task<IReadOnlyList<string>?> GetVersions(NuGetFeed feed, string packageId)
    {
        PackageVersion.ValidateId(packageId);
        var baseAddress = await ResolveFlatContainerBase(feed);
        using var response = await Get(feed, $"{baseAddress}/{Uri.EscapeDataString(packageId.ToLowerInvariant())}/index.json");
        if (HasCredentials(feed) && IsRedirect(response))
        {
            throw RedirectRefusal(feed, response);
        }
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.TryGetProperty("versions", out var versions) && versions.ValueKind == JsonValueKind.Array
            ? versions.EnumerateArray().Where(version => version.ValueKind == JsonValueKind.String)
                .Select(version => version.GetString()!).Where(PackageVersion.IsValid).ToArray()
            : [];
    }

    /// <summary>
    /// Resolves the latest stable version of a package, preferring stable over prerelease.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <returns>The latest stable version, or the latest prerelease when only prereleases exist.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public async Task<string> GetLatestVersion(NuGetFeed feed, string packageId)
    {
        if (IsLocalFolder(feed))
        {
            return GetLatestLocalVersion(feed, packageId)
                ?? throw new TemplatePackageAcquisitionError($"package '{packageId}' was not found in local feed {DescribeFeed(feed)}.");
        }
        var versions = await GetVersions(feed, packageId)
            ?? throw new TemplatePackageAcquisitionError($"package '{packageId}' was not found on feed {DescribeFeed(feed)}.");
        return PackageVersion.SelectLatest(versions);
    }

    /// <summary>
    /// Downloads a package as a stream.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <param name="packageId">The package id.</param>
    /// <param name="version">The exact version.</param>
    /// <returns>A stream over the nupkg bytes.</returns>
    /// <exception cref="TemplatePackageAcquisitionError">Thrown when the package cannot be acquired.</exception>
    public async Task<Stream> DownloadPackage(NuGetFeed feed, string packageId, string version)
    {
        PackageVersion.ValidateId(packageId);
        PackageVersion.Validate(version);
        var baseAddress = await ResolveFlatContainerBase(feed);
        var id = Uri.EscapeDataString(packageId.ToLowerInvariant());
        var transportVersion = Uri.EscapeDataString(version.ToLowerInvariant());
        var url = $"{baseAddress}/{id}/{transportVersion}/{id}.{transportVersion}.nupkg";
        using var response = await Get(feed, url);
        if (!response.IsSuccessStatusCode)
        {
            throw new TemplatePackageAcquisitionError(
                $"failed to download '{packageId}' {version} from feed '{feed.Name}': {DescribeStatus(response)}.");
        }
        return new MemoryStream(await response.Content.ReadAsByteArrayAsync(), writable: false);
    }

    static bool IsMetadata(ZipArchiveEntry entry) => entry.FullName.Replace('\\', '/').StartsWith("_rels/", StringComparison.Ordinal)
        || entry.FullName.Replace('\\', '/').StartsWith("package/", StringComparison.Ordinal);

    static HttpClient CreateAuthenticatedClient(SocketsHttpHandler handler, bool disposeHandler)
    {
        handler.AllowAutoRedirect = false;
        handler.UseCookies = false;
        var client = new HttpClient(handler, disposeHandler);
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("cratis-cli", "1.0"));
        return client;
    }

    static bool HasCredentials(NuGetFeed feed) => feed.Username is not null && feed.Password is not null;

    static (string Scheme, string Host, int Port) Origin(Uri uri) => (uri.Scheme, uri.IdnHost.ToLowerInvariant(), uri.Port);

    static Uri? HttpSource(NuGetFeed feed) =>
        Uri.TryCreate(feed.Url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri
            : null;

    static string DescribeFeed(NuGetFeed feed) => HttpSource(feed) is { } source
        ? $"'{feed.Name}' ({source.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped)})"
        : $"'{feed.Name}'";

    /// <summary>Formats the status code without server-supplied text that could include request details.</summary>
    /// <param name="response">The feed response.</param>
    /// <returns>The numeric and symbolic status code.</returns>
    static string DescribeStatus(HttpResponseMessage response) => $"{(int)response.StatusCode} {response.StatusCode}";

    static bool IsRedirect(HttpResponseMessage response) => (int)response.StatusCode is >= 300 and < 400;

    static TemplateFeedRefusedError RedirectRefusal(NuGetFeed feed, HttpResponseMessage response) =>
        new($"feed '{feed.Name}' returned HTTP {(int)response.StatusCode}; redirects are not allowed for this feed request.");

    async Task<HttpResponseMessage> Get(NuGetFeed feed, string url)
    {
        var source = HttpSource(feed);
        if (source is { UserInfo.Length: > 0 })
        {
            throw new TemplateFeedRefusedError($"feed '{feed.Name}' must not include user information in its source URL.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!HasCredentials(feed))
        {
            return await _client.SendAsync(request);
        }

        if (source is null || source.Scheme != Uri.UriSchemeHttps)
        {
            throw new TemplateFeedRefusedError($"feed '{feed.Name}' must use HTTPS when credentials are configured.");
        }

        if (request.RequestUri is not { IsAbsoluteUri: true } destination || Origin(destination) != Origin(source))
        {
            return await _client.SendAsync(request);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{feed.Username}:{feed.Password}")));
        var response = await _authenticatedClient.SendAsync(request);
        if (IsRedirect(response))
        {
            using (response)
            {
                throw RedirectRefusal(feed, response);
            }
        }
        return response;
    }

    async Task<string> ResolveFlatContainerBase(NuGetFeed feed)
    {
        using var response = await Get(feed, feed.Url);
        if (!response.IsSuccessStatusCode)
        {
            throw new TemplatePackageAcquisitionError(
                $"failed to read service index for feed {DescribeFeed(feed)}: {DescribeStatus(response)}.");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        foreach (var resource in document.RootElement.GetProperty("resources").EnumerateArray())
        {
            if (!resource.TryGetProperty("@type", out var type))
            {
                continue;
            }

            // The flat container is typed "PackageBaseAddress/3.0.0" on nuget.org and
            // "FlatContainer" on several proxy feeds — accept both.
            var resourceType = type.GetString();
            if (resourceType?.StartsWith("PackageBaseAddress", StringComparison.Ordinal) != true
                && resourceType?.StartsWith("FlatContainer", StringComparison.Ordinal) != true)
            {
                continue;
            }

            if (resource.TryGetProperty("@id", out var id))
            {
                return id.GetString()!.TrimEnd('/');
            }
        }

        throw new TemplatePackageAcquisitionError($"feed {DescribeFeed(feed)} does not expose a flat container resource.");
    }
}
