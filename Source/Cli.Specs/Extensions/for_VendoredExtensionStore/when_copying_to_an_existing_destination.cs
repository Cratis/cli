// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Cli.Extensions.for_VendoredExtensionStore;

public class when_copying_to_an_existing_destination
{
    [Fact]
    public async Task should_keep_the_verified_copy_when_interrupted_while_copying_parts()
    {
        using var project = new ExtensionProject();
        using var cancellation = new CancellationTokenSource();
        var existing = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.AllowPublisher();
        project.Lock("2", existing);
        var destination = new VendoredExtensionStore(project.Workspace().VendorFolder);
        await destination.Push(existing, CancellationToken.None);
        var interrupted = existing with { Parts = new InterruptedParts(existing.Parts, cancellation) };

        var failure = await Catch.Exception(() => destination.Push(interrupted, cancellation.Token));
        var restored = await project.Service().Restore(project.Workspace(), true, CancellationToken.None);

        (failure is OperationCanceledException).ShouldBeTrue();
        restored.Outcomes.Single().Status.ShouldEqual("restored");
        project.Cache.TryRead(existing.Digest).AsSpan().SequenceEqual(existing.Contract).ShouldBeTrue();
        project.Registry.Pulls.ShouldEqual(0);
    }

    [Theory]
    [InlineData("different origin", ExtensionFailureKind.Mismatched)]
    [InlineData("corrupt", ExtensionFailureKind.Mismatched)]
    [InlineData("unsigned", ExtensionFailureKind.NotSigned)]
    public async Task should_refuse_a_conflicting_or_invalid_copy(string conflict, ExtensionFailureKind expected)
    {
        using var project = new ExtensionProject();
        var existing = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        var destination = new VendoredExtensionStore(project.Workspace().VendorFolder);
        await destination.Push(existing, CancellationToken.None);
        await destination.Push(existing, CancellationToken.None);
        var candidate = conflict switch
        {
            "different origin" => ExtensionPackageFactory.Signed(existing.Version, ExtensionContracts.Stripe2, resolved: "registry.other/cratis/extension-stripe"),
            "corrupt" => existing with { Contract = [1, 2, 3] },
            _ => existing with { Signature = null }
        };

        var failure = (ExtensionFailure)await Catch.Exception(() => destination.Push(candidate, CancellationToken.None));
        var retained = await destination.Pull(existing.Resolved, existing.Version, CancellationToken.None);

        failure.Kind.ShouldEqual(expected);
        retained!.Contract.AsSpan().SequenceEqual(existing.Contract).ShouldBeTrue();
        retained.Signature!.Signature.AsSpan().SequenceEqual(existing.Signature!.Signature).ShouldBeTrue();
    }

    sealed class InterruptedParts(IReadOnlyList<ArtifactPart> parts, CancellationTokenSource cancellation) : IReadOnlyList<ArtifactPart>
    {
        public ArtifactPart this[int index] => parts[index];

        public int Count => parts.Count;

        public IEnumerator<ArtifactPart> GetEnumerator()
        {
            yield return parts[0];
            cancellation.Cancel();
            yield return parts[1];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
