// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_DesktopMcp.given;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.on_windows;

public class when_replacing_an_inherited_configuration : given.a_broad_inheritable_dacl
{
    void Establish()
    {
        if (OperatingSystem.IsWindows()) CreateBroadFile(_path);
    }

    void Because()
    {
        if (OperatingSystem.IsWindows()) Save();
    }

    [windows_only.Fact]
    void should_publish_the_replacement_and_remove_inherited_readers()
    {
        ReadContext().ShouldEqual(Replacement);
#pragma warning disable CA1416 // The Windows-only fact excludes other platforms during discovery.
        ShouldHaveOnlyCurrentUserAccess();
#pragma warning restore CA1416
        ShouldLeaveOnlyTheConfiguration();
    }
}
