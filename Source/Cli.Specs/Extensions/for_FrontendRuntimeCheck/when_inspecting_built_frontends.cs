// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Extension;
using Cratis.Cli.Extensions.Verification;
using Cratis.Cli.Extensions.Verification.Frontend;
using Spectre.Console.Cli;

namespace Cratis.Cli.Extensions.for_FrontendRuntimeCheck;

public class when_inspecting_built_frontends : Cratis.Cli.Extensions.given.a_valid_package
{
    const string React = "export const Card = reactComponent(() => jsx('div', { children: label }));";
    const string Mount = "export const Card = mountComponent(() => undefined, ['android', 'web']);";
    const string Imports =
        "import { mountComponent, reactComponent } from '@cratis/scene.extensions';\n" +
        "import { jsx } from 'react/jsx-runtime';\n" +
        "import { label } from './chunk.js';\n" +
        "if (!document.createElement('div') || !globalThis.MutationObserver) throw new Error('DOM required');\n" +
        "console.log('Ordinary package output');";

    [Theory]
    [InlineData("react", React, VerifyStatus.Passed)]
    [InlineData("mount", Mount, VerifyStatus.Passed)]
    [InlineData("react", Mount, VerifyStatus.Failed)]
    [InlineData("mount", "export const Card = mountComponent(() => undefined, ['web']);", VerifyStatus.Failed)]
    [InlineData("mount", "export const Card = mountComponent(() => undefined, ['web', 'web']);", VerifyStatus.Failed)]
    [InlineData("mount", "export const Card = { kind: 'mount', mount() {}, platforms: [] };", VerifyStatus.Failed)]
    [InlineData("react", "export const Card = { kind: 'react', component() {}, platforms: ['android'] };", VerifyStatus.Failed)]
    [InlineData("react", "export const Card = { kind: 'react', component: {}, platforms: ['web'] };", VerifyStatus.Failed)]
    [InlineData("react", "export {};", VerifyStatus.Failed)]
    [InlineData("react", React + "\nexport const Extra = Card;", VerifyStatus.Failed)]
    [InlineData("react", "throw new Error('import failed');", VerifyStatus.Failed)]
    async Task should_compare_real_module_exports_using_the_embedded_harness(string kind, string exports, VerifyStatus expected)
    {
        Assert.SkipWhen(NodeRunner.FindExecutable() is null, "Node.js not found");
        if (string.Equals(kind, "mount", StringComparison.Ordinal))
        {
            ChangeContract("kind react\n    platform web", "kind mount\n    platform web android");
        }

        Write("frontend/chunk.js", "export const label = 'card';");
        Write("frontend/index.js", Imports + "\n" + exports);
        var report = await RuntimeChecks.CreateVerifier(null, true).Verify("demo", Folder, new(), TestContext.Current.CancellationToken);
        var result = report.Checks.Single(check => string.Equals(check.Check, "frontend", StringComparison.Ordinal));
        Assert.True(result.Status == expected, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
    }

    [Fact]
    async Task should_reject_an_entry_that_tries_to_read_an_existing_file_outside_the_workspace()
    {
        Assert.SkipWhen(NodeRunner.FindExecutable() is null, "Node.js not found");
        Write("frontend/chunk.js", "export const label = 'card';");
        var unstagedEntry = JsonSerializer.Serialize(Path.Combine(Folder, "frontend", "chunk.js"));
        Write("frontend/index.js", Imports + "\n" +
            "import { readFileSync } from 'node:fs';\n" +
            $"try {{ readFileSync({unstagedEntry}); }} catch (error) {{\n" +
            "    if (error.code === 'ERR_ACCESS_DENIED') throw new Error('outside-workspace read denied');\n" +
            "    throw error;\n" +
            "}\n" + React);
        var report = await RuntimeChecks.CreateVerifier(null, true).Verify("demo", Folder, new(), TestContext.Current.CancellationToken);
        var result = report.Checks.Single(check => string.Equals(check.Check, "frontend", StringComparison.Ordinal));
        result.Status.ShouldEqual(VerifyStatus.Failed);
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "EXTV060" &&
            diagnostic.Message.Contains("outside-workspace read denied", StringComparison.Ordinal));
    }

    [Fact]
    async Task should_not_import_unbuilt_entry_until_explicitly_requested()
    {
        var app = new CommandApp<VerifyExtensionCommand>();
        var args = new[] { Folder, "--root", Folder, "-o", "json" };
        (await app.RunAsync(args, TestContext.Current.CancellationToken)).ShouldEqual(ExitCodes.Success);
        Assert.SkipWhen(NodeRunner.FindExecutable() is null, "Node.js not found");
        var optedIn = new CommandApp<VerifyExtensionCommand>();
        (await optedIn.RunAsync([.. args, "--run-frontend"], TestContext.Current.CancellationToken)).ShouldEqual(ExitCodes.ValidationError);
    }
}
