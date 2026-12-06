// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cratis.Cli.Commands.Extension;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_vendoring_a_mixed_lock
{
    const string Oci = "cratis/stripe";
    const string Npm = "npm:@acme/charts";
    const string NpmVersion = "1.2.0";
    const string NpmPublisher = "npm:@acme";

    [Theory]
    [InlineData(false, null, ExtensionFailureKind.SignatureInvalid)]
    [InlineData(true, ExtensionFailureKind.Unresolvable, ExtensionFailureKind.Unresolvable)]
    public async Task should_preserve_the_original_artifacts_without_using_origins_on_explicit_restore(
        bool toMirror, ExtensionFailureKind? copyFailure, ExtensionFailureKind restoreFailure)
    {
        using var online = new ExtensionProject();
        using var offline = new ExtensionProject();
        using var origin = new FakeRegistryServer();
        using var http = new HttpClient(origin);
        using var mirror = new PrivateOciMirror();
        using var publisherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        OciArtifact.Publish(origin, "2.3.1", ExtensionContracts.Stripe2, key: publisherKey);
        PublishNpm(origin);
        var originHttp = new RegistryHttp(http, new FixedCredentials());
        var registries = new RoutingExtensionRegistry(new OciExtensionRegistry(originHttp), new NpmExtensionRegistry(originHttp));
        var oci = (await registries.Pull(ExtensionPackageFactory.StripeResolved, "2.3.1", CancellationToken.None))!;
        var npm = (await registries.Pull(Npm, NpmVersion, CancellationToken.None))!;
        PinMixedLock(online, oci, npm);
        PinMixedLock(offline, oci, npm);
        var before = await File.ReadAllBytesAsync(offline.LockPath, TestContext.Current.CancellationToken);
        var location = toMirror ? PrivateOciMirror.Location : Path.Combine(online.Root, "vendor");
        var destination = ExtensionCommandSupport.OpenDestination(location, mirror.Connect());
        var onlinePackages = Packages(online, registries, null, oci.Signature!);

        var vendored = await new ExtensionService(onlinePackages, online.Cache).Vendor(online.Workspace(), destination, CancellationToken.None);
        OutcomeFor(vendored, Oci).Status.ShouldEqual("vendored");
        OutcomeFor(vendored, Npm).Failure.ShouldEqual(copyFailure);

        origin.Requests.Clear();
        var explicitSource = ExtensionCommandSupport.OpenSource(location, mirror.Connect())!;

        // Reopen the origin transport so neither the packument nor the key lookup can use a warm registry instance.
        var offlineRegistries = new RoutingExtensionRegistry(new OciExtensionRegistry(originHttp), new NpmExtensionRegistry(originHttp));
        var offlinePackages = Packages(offline, offlineRegistries, explicitSource, oci.Signature!);
        var restored = await new ExtensionService(offlinePackages, offline.Cache).Restore(offline.Workspace(), true, CancellationToken.None);

        var admitted = OutcomeFor(restored, Oci);
        admitted.Status.ShouldEqual("restored");
        admitted.Version.ShouldEqual(oci.Version);
        admitted.Digest.ShouldEqual(oci.Digest);
        admitted.Publisher.ShouldEqual(oci.Signature!.Publisher);
        offline.Cache.TryRead(oci.Digest).AsSpan().SequenceEqual(oci.Contract).ShouldBeTrue();
        SameRelease(await offlinePackages.Fetch(offline.Workspace().Lock.Find(Oci)!, CancellationToken.None), oci);
        if (!toMirror) SameRelease((await explicitSource.Pull(Npm, npm.Version, CancellationToken.None))!, npm);
        OutcomeFor(restored, Npm).Failure.ShouldEqual(restoreFailure);
        offline.Cache.TryRead(npm.Digest).ShouldBeNull();
        (await File.ReadAllBytesAsync(offline.LockPath, TestContext.Current.CancellationToken)).SequenceEqual(before).ShouldBeTrue();
        origin.Requests.ShouldBeEmpty();
    }

    static void PinMixedLock(ExtensionProject project, RegistryPackage oci, RegistryPackage npm)
    {
        File.WriteAllText(Path.Combine(project.Model, "charts.play"), $"system Charts\n  extension \"{Npm}\" version 1\n");
        project.Lock("2", oci, Oci);
        var lockFile = ExtensionLock.Parse(project.LockText).Value!;
        File.WriteAllText(project.LockPath, lockFile.With(new(Npm, "1", npm.Resolved, npm.Version, npm.Digest, ExtensionHashes.Of(npm.Contract), NpmPublisher)).Format());
    }

    static ExtensionPackages Packages(ExtensionProject project, IExtensionRegistry origin, IExtensionRegistry? source, SignatureEvidence ociSignature)
    {
        var trust = new ExtensionTrust(new([new(ociSignature.Publisher, ociSignature.Fingerprint), new(NpmPublisher)]), project.Root, new FixedPublisherPrompt());
        return new(origin, source, new(project.Workspace().VendorFolder), trust);
    }

    static ExtensionOutcome OutcomeFor(ExtensionReport report, string reference) => report.Outcomes.Single(outcome => outcome.Reference == reference);

    static void SameRelease(RegistryPackage copy, RegistryPackage original)
    {
        copy.Resolved.ShouldEqual(original.Resolved);
        copy.Version.ShouldEqual(original.Version);
        copy.Digest.ShouldEqual(original.Digest);
        copy.Contract.AsSpan().SequenceEqual(original.Contract).ShouldBeTrue();
        copy.Parts.Select(part => ExtensionHashes.Of(part.Content)).ShouldEqual(original.Parts.Select(part => ExtensionHashes.Of(part.Content)));
        copy.Signature!.Publisher.ShouldEqual(original.Signature!.Publisher);
        copy.Signature.Payload.AsSpan().SequenceEqual(original.Signature.Payload).ShouldBeTrue();
        copy.Signature.Signature.AsSpan().SequenceEqual(original.Signature.Signature).ShouldBeTrue();
    }

    static void PublishNpm(FakeRegistryServer server)
    {
        const string tarballPath = "/@acme/charts/-/charts-1.2.0.tgz";
        var tarball = TarLayer.Build(true, new Dictionary<string, string> { ["package/contract.play"] = ExtensionContracts.Stripe2 });
        var integrity = "sha512-" + Convert.ToBase64String(SHA512.HashData(tarball));
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var payload = Encoding.UTF8.GetBytes($"@acme/charts@{NpmVersion}:{integrity}");
        var signature = key.SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        server.Serve(tarballPath, "application/gzip", tarball)
            .Serve("/-/npm/v1/keys", JsonSerializer.Serialize(new { keys = new[] { new { keyid = "fixture", key = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()) } } }))
            .Serve("/@acme%2Fcharts", JsonSerializer.Serialize(new
            {
                versions = new Dictionary<string, object>
                {
                    [NpmVersion] = new { dist = new { tarball = NpmExtensionRegistry.DefaultRegistry + tarballPath, integrity, signatures = new[] { new { keyid = "fixture", sig = Convert.ToBase64String(signature) } } } }
                }
            }));
    }
}
