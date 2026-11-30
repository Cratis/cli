// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_selecting_references_to_update
{
    [Theory]
    [InlineData("Payments", false)]
    [InlineData("Payments", true)]
    [InlineData(null, false)]
    [InlineData(null, true)]
    public async Task should_check_shared_uses_and_commit_each_eligible_reference_independently(string? system, bool allowIncompatible)
    {
        const string otherReference = "cratis/mail";
        const string otherAddress = "ghcr.io/cratis/extension-mail";
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var path = Path.Combine(project.Model, "payments.play");
        var model = await File.ReadAllTextAsync(path, CancellationToken.None);
        var sharedModel = model.Replace("when Payments.", "when Checkout.") + "\nsystem Checkout\n  extension \"cratis/stripe\" version 2\n\nsystem Mail\n  extension \"cratis/mail\" version 2\n";
        await File.WriteAllTextAsync(path, sharedModel, CancellationToken.None);
        var stripe = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        var mail = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2, resolved: otherAddress);
        project.Lock("2", mail, otherReference);
        var mailEntry = ExtensionLock.Parse(project.LockText).Value!.Find(otherReference)!;
        project.Lock("2", stripe);
        await File.WriteAllTextAsync(project.LockPath, ExtensionLock.Parse(project.LockText).Value!.With(mailEntry).Format(), CancellationToken.None);
        project.Registry.With(
            stripe,
            mail,
            ExtensionPackageFactory.Signed("2.4.0", ExtensionContracts.Stripe3WithoutTrigger),
            ExtensionPackageFactory.Signed("2.4.0", ExtensionContracts.Stripe3WithRefund, resolved: otherAddress));

        var report = await project.Service().Update(project.Workspace(), system, false, allowIncompatible, CancellationToken.None);

        report.Outcomes.Count.ShouldEqual(system is null ? 2 : 1);
        report.Outcomes.Single(outcome => outcome.Reference == "cratis/stripe").Failure.ShouldEqual(allowIncompatible ? null : ExtensionFailureKind.Incompatible);
        var sharedUse = report.Changes.Single(change => change.Reference == "cratis/stripe").IncompatibleUses.Single();
        sharedUse.StartsWith($"{Path.GetFileName(path)}:", StringComparison.Ordinal).ShouldBeTrue();
        sharedUse.ShouldContain(DiagnosticCodes.ExtensionIncompatibleUse);
        var committed = ExtensionLock.Parse(project.LockText).Value!;
        committed.Find("cratis/stripe")!.Version.ShouldEqual(allowIncompatible ? "2.4.0" : "2.3.1");
        committed.Find(otherReference)!.Version.ShouldEqual(system is null ? "2.4.0" : "2.3.1");
    }

    [Fact]
    public async Task should_update_a_range_that_resolves_to_the_existing_release()
    {
        using var project = new ExtensionProject(version: "2.3");
        project.AllowPublisher();
        var package = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Registry.With(package);
        project.Lock("2", package);

        var report = await project.Service().Update(project.Workspace(), null, false, false, CancellationToken.None);

        report.Outcomes.Single().Status.ShouldEqual("updated");
        report.Changes.Single().Added.ShouldBeEmpty();
        report.Changes.Single().Removed.ShouldBeEmpty();
        var entry = ExtensionLock.Parse(project.LockText).Value!.Find("cratis/stripe")!;
        entry.Range.ShouldEqual("2.3");
        entry.Digest.ShouldEqual(package.Digest);
    }
}
