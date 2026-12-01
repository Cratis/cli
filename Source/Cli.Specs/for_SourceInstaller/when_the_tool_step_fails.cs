// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SourceInstaller;

[Collection(CliSpecsCollection.Name)]
public class when_the_tool_step_fails : given.a_source_installer
{
    void Establish()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        FakeDotnet("exit 1");
    }

    void Because()
    {
        if (!OperatingSystem.IsWindows())
        {
            RunInstaller();
        }
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_fail() => _exitCode.ShouldNotEqual(0);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_not_uninstall_the_existing_tool() => Calls.ShouldNotContain(_ => _.Contains("uninstall"));
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_not_install_completions() => Calls.ShouldNotContain(_ => _.StartsWith("cratis"));
}
