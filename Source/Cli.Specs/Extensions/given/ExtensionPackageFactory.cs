// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Builds signed and unsigned packages for the extension specifications.
/// </summary>
static class ExtensionPackageFactory
{
    public const string StripeResolved = "ghcr.io/cratis/extension-stripe";

    static readonly ConcurrentDictionary<string, ECDsa> _keys = new();

    public static byte[] PublicKeyOf(string publisher) => KeyOf(publisher).ExportSubjectPublicKeyInfo();

    public static string FingerprintOf(string publisher) => SignatureEvidence.FingerprintOf(PublicKeyOf(publisher));

    public static RegistryPackage Signed(string version, string contract, string publisher = "https://github.com/cratis", string resolved = StripeResolved) =>
        With(version, contract, resolved, publisher, true);

    public static RegistryPackage Unsigned(string version, string contract, string resolved = StripeResolved) =>
        With(version, contract, resolved, null, false);

    public static RegistryPackage Forged(string version, string contract, string publisher = "https://github.com/cratis", string resolved = StripeResolved)
    {
        var package = Signed(version, contract, publisher, resolved);
        return package with { Signature = package.Signature! with { Signature = new byte[64] } };
    }

    public static RegistryPackage Tampered(RegistryPackage package, string contract) => package with { Digest = "sha256:" + new string('a', 64), Contract = Encoding.UTF8.GetBytes(contract) };

    static RegistryPackage With(string version, string contract, string resolved, string? publisher, bool signed)
    {
        var contractBytes = new UTF8Encoding(false).GetBytes(contract);
        var contractDigest = FakeRegistryServer.DigestOf(contractBytes);
        const string contractType = "application/octet-stream";
        var config = JsonSerializer.SerializeToUtf8Bytes(new { version });
        var configDigest = FakeRegistryServer.DigestOf(config);
        const string configType = "application/vnd.oci.image.config.v1+json";
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            config = new { mediaType = configType, digest = configDigest, size = config.Length },
            layers = new[]
            {
                new { mediaType = contractType, digest = contractDigest, size = contractBytes.Length, annotations = new Dictionary<string, string> { ["org.opencontainers.image.title"] = "contract.play" } }
            }
        });
        var digest = FakeRegistryServer.DigestOf(manifest);
        SignatureEvidence? evidence = null;
        if (signed)
        {
            var key = PublicKeyOf(publisher!);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                critical = new
                {
                    identity = new Dictionary<string, string> { ["docker-reference"] = $"{resolved}:{version}" },
                    image = new Dictionary<string, string> { ["docker-manifest-digest"] = digest }
                },
                optional = new { publisher, key = Convert.ToBase64String(key) }
            });
            evidence = new(publisher!, SignatureAnchor.Embedded, key, payload, KeyOf(publisher!).SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
        }

        ArtifactPart[] parts =
        [
            new("manifest.json", "application/vnd.oci.image.manifest.v1+json", manifest),
            new($"blob-{configDigest[7..]}", configType, config),
            new($"blob-{contractDigest[7..]}", contractType, contractBytes)
        ];
        return new(ExtensionPackageKind.Oci, resolved, version, digest, contractBytes, parts, evidence);
    }

    static ECDsa KeyOf(string publisher) => _keys.GetOrAdd(publisher, _ => ECDsa.Create(ECCurve.NamedCurves.nistP256));
}
