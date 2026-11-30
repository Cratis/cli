// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Extension;

namespace Cratis.Cli.Extensions.for_OciExtensionRegistry;

public class when_a_mirror_tag_is_already_in_use
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_preserve_the_other_origins_release_and_signature(bool sameManifest)
    {
        using var mirror = new PrivateOciMirror();
        var existing = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        var contract = sameManifest ? ExtensionContracts.Stripe2 : ExtensionContracts.Stripe3WithRefund;
        var other = ExtensionPackageFactory.Signed(existing.Version, contract, resolved: "registry.other/cratis/extension-stripe");
        var destination = ExtensionCommandSupport.OpenDestination(PrivateOciMirror.Location, mirror.Connect());
        await destination.Push(existing, CancellationToken.None);
        var manifestWrites = mirror.ManifestWrites;
        await destination.Push(existing, CancellationToken.None);

        var collision = (ExtensionFailure)await Catch.Exception(() => destination.Push(other, CancellationToken.None));
        var source = ExtensionCommandSupport.OpenSource(PrivateOciMirror.Location, mirror.Connect())!;
        var retained = (await source.Pull(existing.Resolved, existing.Version, CancellationToken.None))!;

        collision.Kind.ShouldEqual(ExtensionFailureKind.Mismatched);
        mirror.ManifestWrites.ShouldEqual(manifestWrites);
        retained.Digest.ShouldEqual(existing.Digest);
        retained.Signature!.Payload.AsSpan().SequenceEqual(existing.Signature!.Payload).ShouldBeTrue();
        retained.Signature.Signature.AsSpan().SequenceEqual(existing.Signature.Signature).ShouldBeTrue();
    }
}
