// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SourceInstaller;

[Collection(CliSpecsCollection.Name)]
public class when_installing : given.a_source_installer
{
    string _packDirectory = null!;
    string _version = null!;
    string _toolCall = null!;

    void Establish()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        FakeDotnet("exit 0");
    }

    void Because()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        RunInstaller();
        var pack = Calls.First(_ => _.StartsWith("dotnet pack"));
        var arguments = pack.Split(' ');
        _packDirectory = arguments[Array.IndexOf(arguments, "-o") + 1];
        _version = "1.0.0-" + arguments.First(_ => _.StartsWith("-p:VersionSuffix=")).Split('=')[1];
        _toolCall = Calls.First(_ => _.StartsWith("dotnet tool"));
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_succeed() => _exitCode.ShouldEqual(0);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_not_uninstall_the_existing_tool() => Calls.ShouldNotContain(_ => _.Contains("uninstall"));
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_update_to_the_exact_built_version() => _toolCall.ShouldContain($"--version {_version} ");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_use_only_the_private_pack_directory_as_source() => _toolCall.ShouldContain($"--source {_packDirectory}");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_install_completions() => Calls.ShouldContain(_ => _.StartsWith("cratis completions install"));
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_remove_the_private_pack_directory() => Directory.Exists(_packDirectory).ShouldBeFalse();
}
