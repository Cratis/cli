// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_DesktopMcp.given;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.on_windows;

public class when_replacement_is_blocked : given.a_broad_inheritable_dacl
{
    Exception? _error;

    void Establish()
    {
        if (OperatingSystem.IsWindows()) CreateBroadFile(_path);
    }

    void Because()
    {
        if (!OperatingSystem.IsWindows()) return;

        // A reader without delete sharing prevents a rename over the existing file.
        using var original = File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        _error = Catch.Exception(Save);
    }

    [windows_only.Fact]
    void should_preserve_the_previous_configuration_and_remove_the_staged_file()
    {
        (_error is IOException or UnauthorizedAccessException).ShouldBeTrue();
        File.ReadAllText(_path).ShouldEqual(Original);
        ShouldLeaveOnlyTheConfiguration();
    }
}
