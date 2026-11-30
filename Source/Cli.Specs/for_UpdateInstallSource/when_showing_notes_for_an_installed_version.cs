// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_showing_notes_for_an_installed_version : Specification
{
    [Theory]
    [InlineData(CliUpdateStrategy.DotNetTool, OutputFormats.Plain, true)]
    [InlineData(CliUpdateStrategy.Homebrew, OutputFormats.Table, false)]
    async Task should_run_the_installed_executable_and_keep_the_notes_options(CliUpdateStrategy strategy, string format, bool yes)
    {
        const string PreviousVersion = "3.165.3";
        const string InstalledVersion = "3.166.0";
        var install = Directory.CreateTempSubdirectory("cratis-install-");
        try
        {
            var command = OperatingSystem.IsWindows() ? "cratis.exe" : "cratis";
            var cellar = Path.Combine(install.FullName, "Cellar", "cratis");
            var installedBin = strategy == CliUpdateStrategy.DotNetTool
                ? Path.Combine(install.FullName, ".dotnet", "tools")
                : Path.Combine(cellar, InstalledVersion, "bin");
            Directory.CreateDirectory(installedBin);
            var executable = Path.Combine(installedBin, command);
            await File.WriteAllTextAsync(executable, string.Empty, TestContext.Current.CancellationToken);
            var anchor = strategy == CliUpdateStrategy.DotNetTool
                ? install.FullName
                : Path.Combine(cellar, PreviousVersion, "bin", command);
            ProcessStartInfo? launch = null;

            var shown = await CliUpdate.RunReleaseNotes(strategy, anchor, InstalledVersion, PreviousVersion, format, yes, startInfo =>
            {
                launch = startInfo;
                return Task.FromResult(true);
            });

            shown.ShouldBeTrue();
            launch.ShouldNotBeNull();
            launch.FileName.ShouldEqual(executable);
            launch.RedirectStandardOutput.ShouldBeFalse();
            string[] options = ["release-notes", "--since", PreviousVersion, "--output", format];
            launch.ArgumentList.ToArray().ShouldEqual(yes ? [.. options, "--yes"] : options);
        }
        finally
        {
            install.Delete(recursive: true);
        }
    }
}
