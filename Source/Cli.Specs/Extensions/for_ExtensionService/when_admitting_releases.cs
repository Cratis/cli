// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Extension;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_admitting_releases
{
    [Theory]
    [InlineData("restore", null)]
    [InlineData("restore", ExtensionFailureKind.Unresolvable)]
    [InlineData("restore", ExtensionFailureKind.Unallowed)]
    [InlineData("restore", ExtensionFailureKind.NotSigned)]
    [InlineData("restore", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("restore", ExtensionFailureKind.Mismatched)]
    [InlineData("update", null)]
    [InlineData("update", ExtensionFailureKind.Unresolvable)]
    [InlineData("update", ExtensionFailureKind.Unallowed)]
    [InlineData("update", ExtensionFailureKind.NotSigned)]
    [InlineData("update", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("update", ExtensionFailureKind.Mismatched)]
    [InlineData("vendor", null)]
    [InlineData("vendor", ExtensionFailureKind.Unresolvable)]
    [InlineData("vendor", ExtensionFailureKind.Unallowed)]
    [InlineData("vendor", ExtensionFailureKind.NotSigned)]
    [InlineData("vendor", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("vendor", ExtensionFailureKind.Mismatched)]
    public async Task should_apply_the_same_admission_checks_before_writing(string operation, ExtensionFailureKind? failure)
    {
        using var project = new ExtensionProject();
        if (failure != ExtensionFailureKind.Unallowed) project.AllowPublisher();
        var original = ExtensionPackageFactory.Signed(operation == "update" ? "2.2.0" : "2.3.1", ExtensionContracts.Stripe2);
        var offered = Release(failure, operation != "update");
        project.Lock("2", original);
        var before = project.LockText;
        if (failure != ExtensionFailureKind.Unresolvable) project.Registry.With(offered);
        if (operation == "update" && failure is null) project.Registry.With(original);
        var destination = Path.Combine(project.Root, "copies");
        var service = project.Service();
        var report = operation switch
        {
            "restore" => await service.Restore(project.Workspace(), true, CancellationToken.None),
            "update" => await service.Update(project.Workspace(), null, false, true, CancellationToken.None),
            _ => await service.Vendor(project.Workspace(), new VendoredExtensionStore(destination), CancellationToken.None)
        };

        report.Outcomes.Single().Failure.ShouldEqual(failure);
        ExtensionCommandSupport.ExitCodeOf(report).ShouldEqual(failure switch
        {
            null => ExitCodes.Success,
            ExtensionFailureKind.Unresolvable => ExitCodes.NotFound,
            _ => ExitCodes.ValidationError
        });
        if (operation != "update" || failure is not null) project.LockText.ShouldEqual(before);
        else project.LockText.ShouldNotEqual(before);
        Directory.Exists(destination).ShouldEqual(operation == "vendor" && failure is null);
        if (failure is not null) project.Cache.TryRead(offered.Digest).ShouldBeNull();
    }

    static RegistryPackage Release(ExtensionFailureKind? failure, bool pinned) => failure switch
    {
        ExtensionFailureKind.NotSigned => ExtensionPackageFactory.Unsigned("2.3.1", ExtensionContracts.Stripe2),
        ExtensionFailureKind.SignatureInvalid => ExtensionPackageFactory.Forged("2.3.1", ExtensionContracts.Stripe2),
        ExtensionFailureKind.Mismatched when pinned => ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe3WithRefund),
        ExtensionFailureKind.Mismatched => ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2, "https://github.com/other"),
        _ => ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2)
    };
}
