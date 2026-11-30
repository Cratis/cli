// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_the_update_process_cannot_start : Specification
{
    string _workingDirectory = null!;
    IOException _launchFailure = null!;
    IOException _error = null!;

    void Establish() => _launchFailure = new IOException();

    async Task Because() => _error = await Assert.ThrowsAsync<IOException>(() => CliUpdate.RunDotNetToolUpdate(null, Path.GetTempPath(), startInfo =>
    {
        _workingDirectory = startInfo.WorkingDirectory;
        throw _launchFailure;
    }));

    [Fact]
    void should_remove_the_staging_and_surface_the_failure()
    {
        _error.ShouldEqual(_launchFailure);
        Directory.Exists(_workingDirectory).ShouldBeFalse();
    }
}
