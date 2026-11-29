// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Scaffolding;
using Cratis.Cli.Extensions.Verification;
using Cratis.Cli.Extensions.Verification.Frontend;
using Cratis.Templating;

namespace Cratis.Cli.Extensions.for_VerifyExtensionCommand;

public class when_generated_packages_are_verified : Specification
{
    [Fact]
    async Task should_verify_all_combinations_and_run_the_built_package_frontends_when_node_is_present()
    {
        var templates = ExtensionTemplateFixture.Create();
        var scaffolder = new ExtensionScaffolder(new TemplatingEngine(Path.Combine(templates, "store")));
        var verifier = RuntimeChecks.CreateVerifier(backendAddress: null, runFrontend: true);
        var expectedPackageStatus = NodeRunner.FindExecutable() is null ? VerifyStatus.Skipped : VerifyStatus.Passed;
        var cancellationToken = TestContext.Current.CancellationToken;
        ExtensionScaffoldRequest[] requests = [.. ExtensionScaffoldVocabulary.Backends.Append("none")
            .SelectMany(backend => ExtensionScaffoldVocabulary.Frontends.Append("none").Select(frontend => new ExtensionScaffoldRequest("Demo", ExtensionScaffoldKind.Extension, backend, frontend)))
            .Concat(ExtensionScaffoldVocabulary.Components.Select(component => new ExtensionScaffoldRequest("Demo", ExtensionScaffoldKind.Package, Component: component)))];
        requests.Length.ShouldEqual(22);
        try
        {
            foreach (var request in requests)
            {
                var output = Path.Combine(templates, "generated", Guid.NewGuid().ToString("N"));
                var result = await scaffolder.Create(request, new(Output: output, TemplatePath: templates), cancellationToken);
                Assert.True(result.Succeeded, result.Error);
                var report = await verifier.Verify("generated", output, new(CompilerVersion: "6.22.0"), cancellationToken);
                Assert.True(report.Passed, string.Join("; ", report.Diagnostics.Select(diagnostic => diagnostic.Code + " " + diagnostic.Message)));
                var frontend = report.Checks.Single(check => string.Equals(check.Check, ExtensionVerifyCodes.FrontendCheck, StringComparison.Ordinal));
                var expected = request.Kind == ExtensionScaffoldKind.Package
                    ? expectedPackageStatus
                    : VerifyStatus.NotApplicable;
                frontend.Status.ShouldEqual(expected);
            }
        }
        finally
        {
            Directory.Delete(templates, recursive: true);
        }
    }
}
