// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_comparison_evidence_is_invalid
{
    [Theory]
    [InlineData("missing pinned release", ExtensionFailureKind.Unresolvable)]
    [InlineData("forged pinned release", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("corrupt cached contract", ExtensionFailureKind.Mismatched)]
    [InlineData("invalid pinned contract", ExtensionFailureKind.Mismatched)]
    [InlineData("invalid candidate contract", ExtensionFailureKind.Mismatched)]
    public async Task should_fail_the_reference_without_moving_it_even_with_the_override(string evidence, ExtensionFailureKind failure)
    {
        const string invalid = "\n  requires platform nowhere\n  ability CreatePaymentIntent idempotent\n";
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var original = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2 + (evidence == "invalid pinned contract" ? invalid : string.Empty));
        var candidate = ExtensionPackageFactory.Signed("2.4.0", ExtensionContracts.Stripe3WithRefund + (evidence == "invalid candidate contract" ? invalid : string.Empty));
        project.Lock("2", original);
        project.Registry.With(candidate);
        if (evidence != "missing pinned release")
        {
            var offered = evidence == "forged pinned release" ? ExtensionPackageFactory.Forged(original.Version, ExtensionContracts.Stripe2) : original;
            project.Registry.With(offered);
        }

        if (evidence == "corrupt cached contract") project.Cache.Store(original.Digest, candidate.Contract);
        var before = await File.ReadAllBytesAsync(project.LockPath, CancellationToken.None);

        var report = await project.Service().Update(project.Workspace(), null, false, true, CancellationToken.None);

        var outcome = report.Outcomes.Single();
        outcome.Failure.ShouldEqual(failure);
        if (evidence == "invalid pinned contract" || evidence == "invalid candidate contract")
        {
            outcome.Message.ShouldContain(DiagnosticCodes.UnknownComponentPlatform);
            outcome.Message.ShouldContain(DiagnosticCodes.DuplicateExtensionMember);
        }

        report.Changes.ShouldBeEmpty();
        report.LockChanged.ShouldBeFalse();
        (await File.ReadAllBytesAsync(project.LockPath, CancellationToken.None)).SequenceEqual(before).ShouldBeTrue();
        project.Cache.TryRead(candidate.Digest).ShouldBeNull();
    }
}
