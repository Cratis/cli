// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_the_notes_path_is_not_an_installed_executable : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_not_follow_a_symbolic_link(bool linkDirectory)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links on Windows requires elevated privileges.");
        var install = Directory.CreateTempSubdirectory("cratis-install-");
        try
        {
            var linked = install.CreateSubdirectory("linked");
            await File.WriteAllTextAsync(Path.Combine(linked.FullName, "cratis"), string.Empty, TestContext.Current.CancellationToken);
            var tools = Path.Combine(install.CreateSubdirectory(".dotnet").FullName, "tools");
            if (linkDirectory)
            {
                Directory.CreateSymbolicLink(tools, linked.FullName);
            }
            else
            {
                Directory.CreateDirectory(tools);
                File.CreateSymbolicLink(Path.Combine(tools, "cratis"), Path.Combine(linked.FullName, "cratis"));
            }

            (await ShowNotes(CliUpdateStrategy.DotNetTool, install.FullName, "3.166.0")).ShouldBeFalse();
        }
        finally
        {
            install.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("..")]
    [InlineData("a/b")]
    async Task should_not_use_a_version_as_a_directory_path(string version)
    {
        var install = Directory.CreateTempSubdirectory("cratis-install-");
        try
        {
            var shim = OperatingSystem.IsWindows() ? "cratis.exe" : "cratis";
            var formula = install.CreateSubdirectory(Path.Combine("Cellar", "cratis"));
            var oldBin = formula.CreateSubdirectory(Path.Combine("3.165.3", "bin"));
            var otherBin = Directory.CreateDirectory(Path.GetFullPath(Path.Combine(formula.FullName, version, "bin")));
            await File.WriteAllTextAsync(Path.Combine(otherBin.FullName, shim), string.Empty, TestContext.Current.CancellationToken);

            (await ShowNotes(CliUpdateStrategy.Homebrew, Path.Combine(oldBin.FullName, shim), version)).ShouldBeFalse();
        }
        finally
        {
            install.Delete(recursive: true);
        }
    }

    [Fact]
    async Task should_not_resolve_a_relative_tool_home() =>
        (await ShowNotes(CliUpdateStrategy.DotNetTool, ".", "3.166.0")).ShouldBeFalse();

    static Task<bool> ShowNotes(CliUpdateStrategy strategy, string anchor, string version) => CliUpdate.RunReleaseNotes(
        strategy,
        anchor,
        version,
        "3.165.3",
        OutputFormats.Plain,
        true,
        _ => throw new InvalidOperationException("Unexpected process launch"));
}
