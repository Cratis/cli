// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Cli.Commands.Extension;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_restoring_from_an_explicit_source
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_report_an_incomplete_mirror_without_using_the_origin_or_cached_evidence(bool warm)
    {
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Registry.With(pinned);
        project.Lock("2", pinned);
        var before = await File.ReadAllBytesAsync(project.LockPath, TestContext.Current.CancellationToken);
        if (warm)
        {
            var seeded = await project.Service().Restore(project.Workspace(), true, CancellationToken.None);
            seeded.Succeeded.ShouldBeTrue();
        }

        var previousPulls = project.Registry.Pulls;
        using var mirror = new FakeRegistryServer();
        using var client = new HttpClient(mirror);
        var source = ExtensionCommandSupport.OpenSource("oci://registry.internal/mirror", new(client, new FixedCredentials()));
        var report = await project.Service(source: source).Restore(project.Workspace(), true, CancellationToken.None);

        report.Outcomes.Single().Failure.ShouldEqual(ExtensionFailureKind.Unresolvable);
        ExtensionCommandSupport.ExitCodeOf(report).ShouldEqual(1);
        project.Registry.Pulls.ShouldEqual(previousPulls);
        mirror.Requests.Count.ShouldEqual(1);
        (await File.ReadAllBytesAsync(project.LockPath, TestContext.Current.CancellationToken)).SequenceEqual(before).ShouldBeTrue();
    }

    [Fact]
    public async Task should_use_the_project_vendor_before_the_selected_source()
    {
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Lock("2", pinned);
        await new VendoredExtensionStore(project.Workspace().VendorFolder).Push(pinned, CancellationToken.None);
        using var mirror = new FakeRegistryServer { Intercept = _ => new(HttpStatusCode.ServiceUnavailable) };
        using var client = new HttpClient(mirror);
        var source = ExtensionCommandSupport.OpenSource("oci://registry.internal/mirror", new(client, new FixedCredentials()));

        var report = await project.Service(source: source).Restore(project.Workspace(), true, CancellationToken.None);

        report.Outcomes.Single().Status.ShouldEqual("restored");
        mirror.Requests.ShouldBeEmpty();
        project.Registry.Pulls.ShouldEqual(0);
    }
}
