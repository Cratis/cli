// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Reads extension packages from, and copies them to, an OCI registry through the distribution API.
/// </summary>
/// <remarks>
/// A package is the artifact at <c language="csharp">host/repository:version</c>. Its contract is a layer titled <c language="csharp">contract.play</c>, or the file
/// <c language="csharp">extension/contract.play</c> inside a tar layer. Its signature is a cosign-layout artifact tagged <c language="csharp">sha256-&lt;manifest hex&gt;.sig</c>.
/// </remarks>
/// <param name="http">The authenticating <see cref="RegistryHttp"/>.</param>
/// <param name="prefix">A repository prefix when the registry mirrors packages beneath one; empty to use the reference's own repository.</param>
/// <param name="hostOverride">The registry host when it mirrors packages from other registries; <see langword="null"/> to use the reference's own host.</param>
public partial class OciExtensionRegistry(RegistryHttp http, string prefix = "", string? hostOverride = null) : IExtensionRegistry, IExtensionDestination
{
    internal const string ManifestMediaType = "application/vnd.oci.image.manifest.v1+json";

    const string ManifestAccept = "application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.v2+json";
    const string SignatureMediaType = "application/vnd.dev.cosign.simplesigning.v1+json";
    const string SignatureAnnotation = "dev.cosignproject.cosign/signature";

    /// <inheritdoc/>
    public string Description => $"oci://{hostOverride}/{prefix}".TrimEnd('/');

    [GeneratedRegex("^\\d+(\\.\\d+){0,2}([-+][0-9A-Za-z.-]+)?$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex VersionTag { get; }

    [GeneratedRegex("<(?<url>[^>]+)>;\\s*rel=\"next\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NextLink { get; }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> Versions(string resolved, CancellationToken cancellationToken)
    {
        var (host, repository) = Locate(resolved);
        var versions = new List<string>();
        var next = (string?)$"/v2/{repository}/tags/list";
        while (next is not null)
        {
            using var response = await http.Send(host, resolved, () => new(HttpMethod.Get, Uri(host, next)), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound) return [];
            RegistryHttp.RequireSuccess(response, resolved);
            using var document = JsonDocument.Parse(await RegistryHttp.ReadBytes(response, resolved, cancellationToken));
            if (document.RootElement.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
            {
                versions.AddRange(tags.EnumerateArray().Select(tag => tag.GetString()).OfType<string>().Where(tag => VersionTag.IsMatch(tag)));
            }

            next = NextPage(response);
        }

        return versions;
    }

    /// <inheritdoc/>
    public async Task<RegistryPackage?> Pull(string resolved, string version, CancellationToken cancellationToken)
    {
        if (!ExtensionAddresses.IsVersion(version)) throw new ExtensionFailure(ExtensionFailureKind.Mismatched, ExtensionAddresses.InvalidReference, "An extension package has an invalid release version.");
        var (host, repository) = Locate(resolved);
        var manifest = await Get(host, resolved, $"/v2/{repository}/manifests/{version}", ManifestAccept, cancellationToken);
        if (manifest is null) return null;
        var digest = Digest(manifest);
        using var document = JsonDocument.Parse(manifest);
        var parts = new List<ArtifactPart> { new("manifest.json", ManifestMediaType, manifest) };
        foreach (var descriptor in Descriptors(document.RootElement).DistinctBy(item => item.Digest))
        {
            var blob = await Get(host, resolved, $"/v2/{repository}/blobs/{descriptor.Digest}", "*/*", cancellationToken)
                ?? throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, resolved, $"{host} does not hold the blob {descriptor.Digest} of '{resolved}' {version}.");
            if (Digest(blob) != descriptor.Digest) throw new ExtensionFailure(ExtensionFailureKind.Mismatched, resolved, $"{host} served bytes for {descriptor.Digest} that do not match it.");
            parts.Add(new(BlobName(descriptor.Digest), descriptor.MediaType, blob));
        }

        var contract = VerifiedContract(digest, parts) ?? throw new ExtensionFailure(ExtensionFailureKind.Mismatched, resolved, $"'{resolved}' {version} holds no extension/contract.play.");
        return new(ExtensionPackageKind.Oci, resolved, version, digest, contract, parts, await Signature(host, resolved, repository, digest, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task Push(RegistryPackage package, CancellationToken cancellationToken)
    {
        if (package.Kind != ExtensionPackageKind.Oci) throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, package.Resolved, $"'{package.Resolved}' is an npm package; vendor it to a folder.");
        var (host, repository) = Locate(package.Resolved);
        var manifest = package.Parts.First(part => part.Name == "manifest.json").Content;
        var releaseTag = new MirrorTag(host, package.Resolved, repository, package.Version);
        var signatureTag = releaseTag with { Tag = SignatureTag(package.Digest) };
        var writeManifest = await IsVacant(releaseTag, manifest, cancellationToken);
        var config = "{}"u8.ToArray();
        var signatureManifest = package.Signature is { } signature ? SignatureManifest(signature, config) : null;
        var writeSignature = signatureManifest is not null && await IsVacant(signatureTag, signatureManifest, cancellationToken);

        foreach (var part in package.Parts.Where(part => part.Name != "manifest.json")) await PutBlob(host, package.Resolved, repository, part.Content, cancellationToken);
        if (package.Signature is not null)
        {
            await PutBlob(host, package.Resolved, repository, config, cancellationToken);
            await PutBlob(host, package.Resolved, repository, package.Signature.Payload, cancellationToken);
        }

        if (writeSignature) await PutManifest(signatureTag, signatureManifest!, cancellationToken);
        if (writeManifest) await PutManifest(releaseTag, manifest, cancellationToken);
    }

    internal static byte[]? VerifiedContract(string digest, IReadOnlyList<ArtifactPart> parts)
    {
        var byName = parts.ToDictionary(part => part.Name, StringComparer.Ordinal);
        if (!byName.Remove("manifest.json", out var manifest) || !Matches(manifest, ManifestMediaType, digest)) return null;

        using var document = JsonDocument.Parse(manifest.Content);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        byte[]? contract = null;
        foreach (var descriptor in Descriptors(document.RootElement))
        {
            if (!byName.TryGetValue(BlobName(descriptor.Digest), out var blob)) return null;
            if (seen.Add(descriptor.Digest) && !Matches(blob, descriptor.MediaType, descriptor.Digest)) return null;
            contract ??= FindContract(blob, descriptor);
        }

        return seen.Count == byName.Count ? contract : null;
    }

    static byte[] SignatureManifest(SignatureEvidence signature, byte[] config) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        schemaVersion = 2,
        mediaType = "application/vnd.oci.image.manifest.v1+json",
        config = new { mediaType = "application/vnd.oci.image.config.v1+json", digest = Digest(config), size = config.Length },
        layers = new[]
        {
            new
            {
                mediaType = SignatureMediaType,
                digest = Digest(signature.Payload),
                size = signature.Payload.Length,
                annotations = new Dictionary<string, string> { [SignatureAnnotation] = Convert.ToBase64String(signature.Signature) }
            }
        }
    });

    static ExtensionFailure DestinationCollision(MirrorTag target) =>
        new(ExtensionFailureKind.Mismatched, target.Reference, $"The OCI destination already holds a different manifest at tag '{target.Tag}'.");

    static HttpRequestMessage Accepting(HttpRequestMessage request, string accept)
    {
        request.Headers.TryAddWithoutValidation("Accept", accept);
        return request;
    }

    static string? NextPage(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var links)) return null;
        var match = NextLink.Match(links.First());
        return match.Success ? match.Groups["url"].Value : null;
    }

    static bool HasDigest([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] byte[]? content, string digest) => content is not null && Digest(content) == digest;

    static bool Matches(ArtifactPart part, string mediaType, string digest) => part.MediaType == mediaType && Digest(part.Content) == digest;

    static byte[]? FindContract(ArtifactPart part, Descriptor descriptor) => descriptor.IsLayer ? ContractIn(part.Content, descriptor) : null;

    static string BlobName(string digest) => $"blob-{digest.Replace("sha256:", string.Empty)}";

    static string Digest(byte[] bytes) => "sha256:" + Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    static string SignatureTag(string digest) => digest.Replace(':', '-') + ".sig";

    static string Uri(string host, string path) => $"{(IsLocal(host) ? "http" : "https")}://{host}{path}";

    static bool IsLocal(string host) => System.Uri.TryCreate($"https://{host}/", UriKind.Absolute, out var uri) && ExtensionAddresses.IsLoopback(uri.Host);

    static IEnumerable<Descriptor> Descriptors(JsonElement manifest)
    {
        if (manifest.TryGetProperty("config", out var config)) yield return Describe(config, false);
        if (!manifest.TryGetProperty("layers", out var layers)) yield break;
        foreach (var layer in layers.EnumerateArray()) yield return Describe(layer, true);
    }

    static Descriptor Describe(JsonElement element, bool isLayer)
    {
        var title = element.TryGetProperty("annotations", out var annotations) && annotations.TryGetProperty("org.opencontainers.image.title", out var value) ? value.GetString() : null;
        var digest = element.GetProperty("digest").GetString();
        if (digest is null || !ExtensionHashes.IsWellFormed(digest)) throw new JsonException();
        return new(digest, element.GetProperty("mediaType").GetString() ?? "application/octet-stream", title, isLayer);
    }

    static byte[]? ContractIn(byte[] blob, Descriptor descriptor)
    {
        if (descriptor.Title == "contract.play") return blob;
        try
        {
            using var raw = new MemoryStream(blob);
            using var stream = blob.Length > 2 && blob[0] == 0x1f && blob[1] == 0x8b ? new GZipStream(raw, CompressionMode.Decompress) : (Stream)raw;
            using var reader = new TarReader(stream);
            while (reader.GetNextEntry() is { } entry)
            {
                if (entry.DataStream is not null && entry.Name.TrimStart('.', '/') == "extension/contract.play")
                {
                    using var copy = new MemoryStream();
                    entry.DataStream.CopyTo(copy);
                    return copy.ToArray();
                }
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            return null;
        }

        return null;
    }

    static HttpRequestMessage CreateManifestUpload(MirrorTag target, byte[] manifest)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, Uri(target.Host, target.Path))
        {
            Content = new ByteArrayContent(manifest) { Headers = { ContentType = new(ManifestMediaType) } }
        };
        request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
        return request;
    }

    (string Host, string Repository) Locate(string resolved)
    {
        ExtensionAddresses.RequireReference(resolved);
        var slash = resolved.IndexOf('/');
        if (resolved.StartsWith("npm:", StringComparison.Ordinal))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, resolved, $"Cannot restore '{resolved}' from an OCI source: npm registry signing keys are not provisioned for offline verification.");
        }

        if (slash <= 0) throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, resolved, "The reference does not name an OCI package.");
        var host = resolved[..slash];
        var repository = resolved[(slash + 1)..];
        return (hostOverride ?? host, prefix.Length == 0 ? repository : $"{prefix.Trim('/')}/{repository}");
    }

    async Task<byte[]?> Get(string host, string reference, string path, string accept, CancellationToken cancellationToken)
    {
        using var response = await http.Send(host, reference, () => Accepting(new(HttpMethod.Get, Uri(host, path)), accept), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (path.Contains("/blobs/", StringComparison.Ordinal)) return await http.ReadDownload(response, reference, cancellationToken);
        RegistryHttp.RequireSuccess(response, reference);
        return await RegistryHttp.ReadBytes(response, reference, cancellationToken);
    }

    async Task<SignatureEvidence?> Signature(string host, string reference, string repository, string digest, CancellationToken cancellationToken)
    {
        var manifest = await Get(host, reference, $"/v2/{repository}/manifests/{SignatureTag(digest)}", ManifestAccept, cancellationToken);
        if (manifest is null) return null;
        using var document = JsonDocument.Parse(manifest);
        var layer = document.RootElement.GetProperty("layers").EnumerateArray().FirstOrDefault();
        if (layer.ValueKind != JsonValueKind.Object || !layer.TryGetProperty("annotations", out var annotations) || !annotations.TryGetProperty(SignatureAnnotation, out var encoded)) return null;
        var digestOfPayload = layer.GetProperty("digest").GetString();
        if (digestOfPayload is null || !ExtensionHashes.IsWellFormed(digestOfPayload)) return null;
        var payload = await Get(host, reference, $"/v2/{repository}/blobs/{digestOfPayload}", "*/*", cancellationToken);
        if (!HasDigest(payload, digestOfPayload)) return null;
        try
        {
            using var simple = JsonDocument.Parse(payload);
            var optional = simple.RootElement.GetProperty("optional");
            return new(optional.GetProperty("publisher").GetString()!, SignatureAnchor.Embedded, Convert.FromBase64String(optional.GetProperty("key").GetString()!), payload, Convert.FromBase64String(encoded.GetString()!));
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            throw new ExtensionFailure(ExtensionFailureKind.SignatureInvalid, reference, $"The signature of '{reference}' does not name its publisher and key.");
        }
    }

    async Task PutBlob(string host, string reference, string repository, byte[] content, CancellationToken cancellationToken)
    {
        var digest = Digest(content);
        using var start = await http.Send(host, reference, () => new(HttpMethod.Post, Uri(host, $"/v2/{repository}/blobs/uploads/")), cancellationToken);
        RegistryHttp.RequireSuccess(start, reference);
        var initial = new Uri(Uri(host, $"/v2/{repository}/blobs/uploads/"));
        var location = start.Headers.Location;
        if (location is null || !System.Uri.TryCreate(initial, location, out var upload))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, reference, "The registry supplied an invalid upload location.");
        }

        if (!ExtensionAddresses.IsRegistryUri(upload) || !RegistryHttp.SameAuthority(initial, upload))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, reference, "The registry upload location does not target its configured authority.");
        }

        var address = upload.AbsoluteUri;
        var target = address + (address.Contains('?') ? "&" : "?") + "digest=" + System.Uri.EscapeDataString(digest);
        using var done = await http.Send(host, reference, () => new(HttpMethod.Put, target) { Content = new ByteArrayContent(content) { Headers = { ContentType = new("application/octet-stream") } } }, cancellationToken);
        RegistryHttp.RequireSuccess(done, reference);
    }

    async Task<bool> IsVacant(MirrorTag target, byte[] manifest, CancellationToken cancellationToken)
    {
        var existing = await Get(target.Host, target.Reference, target.Path, ManifestAccept, cancellationToken);
        if (existing is null) return true;
        if (!existing.AsSpan().SequenceEqual(manifest)) throw DestinationCollision(target);
        return false;
    }

    async Task PutManifest(MirrorTag target, byte[] manifest, CancellationToken cancellationToken)
    {
        using var response = await http.Send(target.Host, target.Reference, () => CreateManifestUpload(target, manifest), cancellationToken);
        if (response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict) throw DestinationCollision(target);
        RegistryHttp.RequireSuccess(response, target.Reference);
    }

    sealed record MirrorTag(string Host, string Reference, string Repository, string Tag)
    {
        internal string Path => $"/v2/{Repository}/manifests/{Tag}";
    }

    sealed record Descriptor(string Digest, string MediaType, string? Title, bool IsLayer);
}
