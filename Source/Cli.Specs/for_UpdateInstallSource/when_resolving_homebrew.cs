// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_UpdateInstallSource;

[Collection(CliSpecsCollection.Name)]
public class when_resolving_homebrew : Specification
{
    DirectoryInfo _bin = null!;
    string? _previousPath;
    string _brew = null!;
    ProcessStartInfo? _refresh;
    ProcessStartInfo? _upgrade;
    ProcessStartInfo? _list;

    void Establish()
    {
        _previousPath = Environment.GetEnvironmentVariable("PATH");
        _bin = Directory.CreateTempSubdirectory("cratis-brew-bin-");
        _brew = Path.Combine(_bin.FullName, OperatingSystem.IsWindows() ? "brew.exe" : "brew");
        File.WriteAllText(_brew, string.Empty);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(_brew, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        Environment.SetEnvironmentVariable("PATH", _bin.FullName);
    }

    async Task Because()
    {
        _refresh = CliUpdate.CreatePreUpdateProcessStartInfo(CliUpdateStrategy.Homebrew);
        _upgrade = CliUpdate.CreateHomebrewUpdateProcessStartInfo();
        await CliUpdate.GetInstalledVersion(CliUpdateStrategy.Homebrew, null, (startInfo, _) =>
        {
            _list = startInfo;
            return Task.FromResult<string?>("cratis 3.166.0");
        });
    }

    [Fact]
    void should_use_the_absolute_homebrew_executable_for_each_command()
    {
        _refresh.ShouldNotBeNull();
        _upgrade.ShouldNotBeNull();
        _list.ShouldNotBeNull();
        _refresh.FileName.ShouldEqual(_brew);
        _upgrade.FileName.ShouldEqual(_brew);
        _list.FileName.ShouldEqual(_brew);
        _refresh.ArgumentList.ToArray().ShouldEqual(["update"]);
    }

    void Destroy()
    {
        Environment.SetEnvironmentVariable("PATH", _previousPath);
        _bin.Delete(recursive: true);
    }
}
