// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CliUpdate;

[Collection(CliSpecsCollection.Name)]
public class when_reading_the_installed_version_and_cancelled : Specification
{
    DirectoryInfo _bin = null!;
    string? _previousPath;
    Exception? _exception;
    string? _failed;

    void Establish()
    {
        // The Homebrew probe reads output only when a brew executable is on PATH.
        _previousPath = Environment.GetEnvironmentVariable("PATH");
        _bin = Directory.CreateTempSubdirectory("cratis-brew-bin-");
        var brew = Path.Combine(_bin.FullName, OperatingSystem.IsWindows() ? "brew.exe" : "brew");
        File.WriteAllText(brew, string.Empty);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(brew, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        Environment.SetEnvironmentVariable("PATH", _bin.FullName);
    }

    async Task Because()
    {
        try
        {
            await CliUpdate.GetInstalledVersion(CliUpdateStrategy.Homebrew, null, (_, _) => throw new OperationCanceledException(), CancellationToken.None);
        }
        catch (Exception exception)
        {
            _exception = exception;
        }

        _failed = await CliUpdate.GetInstalledVersion(CliUpdateStrategy.Homebrew, null, (_, _) => throw new InvalidOperationException(), CancellationToken.None);
    }

    [Fact] void should_propagate_the_cancellation() => (_exception is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_still_treat_other_failures_as_unknown() => _failed.ShouldBeNull();

    void Destroy()
    {
        Environment.SetEnvironmentVariable("PATH", _previousPath);
        _bin.Delete(recursive: true);
    }
}
