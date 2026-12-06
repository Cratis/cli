// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_using_local_package_evidence
{
    const string Publisher = "https://github.com/cratis";

    [Theory]
    [InlineData("removed", ExtensionFailureKind.Unallowed)]
    [InlineData("different project", ExtensionFailureKind.Unallowed)]
    [InlineData("changed key", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("changed references", ExtensionFailureKind.Unallowed)]
    public async Task should_require_current_policy_for_warm_hits(string change, ExtensionFailureKind expected)
    {
        using var project = new ExtensionProject();
        using var otherProject = new ExtensionProject();
        project.AllowPublisher();
        var pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Registry.With(pinned);
        project.Lock("2", pinned);
        var restored = await project.Service().Restore(project.Workspace(), true, CancellationToken.None);
        restored.Succeeded.ShouldBeTrue();
        var current = change == "different project" ? otherProject : project;
        current.Lock("2", pinned);
        var root = current.Root;
        File.Delete(ExtensionAllowList.PathFor(root));
        if (change == "changed key") new ExtensionAllowList([]).Add(root, new(Publisher, ExtensionPackageFactory.FingerprintOf("https://github.com/other")));
        if (change == "changed references") new ExtensionAllowList([]).Add(root, new(Publisher, ExtensionPackageFactory.FingerprintOf(Publisher), ["ghcr.io/acme/*"]));
        var prompt = new FixedPublisherPrompt(true, true);
        var trust = new ExtensionTrust(ExtensionAllowList.Load(root), root, prompt);
        project.Registry.Fails = ExtensionFailureKind.Unreachable;
        var packages = new ExtensionPackages(project.Registry, null, new VendoredExtensionStore(current.Workspace().VendorFolder), trust);
        var report = await new ExtensionService(packages, project.Cache).Restore(current.Workspace(), true, CancellationToken.None);

        report.Outcomes.Single().Failure.ShouldEqual(expected);
        prompt.Asked.ShouldEqual(0);
        report.LockChanged.ShouldBeFalse();
    }

    [Theory]
    [InlineData("part", ExtensionFailureKind.Mismatched)]
    [InlineData("sidecar", ExtensionFailureKind.Mismatched)]
    [InlineData("anchor", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("publisher", ExtensionFailureKind.SignatureInvalid)]
    [InlineData("resolved", ExtensionFailureKind.Mismatched)]
    [InlineData("unsigned", ExtensionFailureKind.NotSigned)]
    public async Task should_check_vendored_bytes_and_signed_evidence(string change, ExtensionFailureKind expected)
    {
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Lock("2", pinned);
        var store = new VendoredExtensionStore(project.Workspace().VendorFolder);
        await store.Push(pinned, CancellationToken.None);
        TamperWithCopy(store.FolderOf(pinned.Digest), pinned, change);
        var before = project.LockText;
        var report = await project.Service().Restore(project.Workspace(), true, CancellationToken.None);

        report.Outcomes.Single().Failure.ShouldEqual(expected);
        project.LockText.ShouldEqual(before);
        project.Cache.TryRead(pinned.Digest).ShouldBeNull();
    }

    [Theory]
    [InlineData(true, false, ExtensionFailureKind.NotLocked)]
    [InlineData(false, true, ExtensionFailureKind.Mismatched)]
    [InlineData(true, true, ExtensionFailureKind.Mismatched)]
    public async Task should_refuse_inconsistent_version_requests(bool locked, bool duplicate, ExtensionFailureKind expected)
    {
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var package = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Lock("1", package);
        if (duplicate)
        {
            await File.WriteAllTextAsync(Path.Combine(project.Model, "additional.play"), "system Additional\n  extension \"cratis/stripe\" version 1\n", TestContext.Current.CancellationToken);
        }

        var before = project.LockText;
        var report = await project.Service().Restore(project.Workspace(), locked, CancellationToken.None);

        report.Outcomes.Single().Failure.ShouldEqual(expected);
        project.LockText.ShouldEqual(before);
        project.Registry.VersionsAsked.ShouldEqual(0);
    }

    [Fact]
    public async Task should_not_admit_a_legacy_cache_when_the_evidence_cannot_be_fetched()
    {
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        project.Lock("2", pinned);
        project.Cache.Store(pinned.Digest, pinned.Contract);
        project.Registry.Fails = ExtensionFailureKind.Unreachable;

        var report = await project.Service().Restore(project.Workspace(), true, CancellationToken.None);

        report.Outcomes.Single().Failure.ShouldEqual(ExtensionFailureKind.Unreachable);
        report.LockChanged.ShouldBeFalse();
    }

    static void TamperWithCopy(string folder, RegistryPackage package, string change)
    {
        if (change == "part" || change == "sidecar")
        {
            var path = change == "part" ? Path.Combine("parts", package.Parts[^1].Name) : "contract.extension";
            File.WriteAllBytes(Path.Combine(folder, path), [1, 2, 3]);
            return;
        }

        var descriptorPath = Path.Combine(folder, "package.json");
        var descriptor = JsonNode.Parse(File.ReadAllText(descriptorPath))!;
        switch (change)
        {
            case "anchor": descriptor["signature"]!["anchor"] = (int)SignatureAnchor.Registry; break;
            case "publisher": descriptor["signature"]!["publisher"] = "https://github.com/other"; break;
            case "resolved": descriptor["resolved"] = "ghcr.io/other/stripe"; break;
            case "unsigned": descriptor["signature"] = null; break;
        }

        File.WriteAllText(descriptorPath, descriptor.ToJsonString());
    }
}
