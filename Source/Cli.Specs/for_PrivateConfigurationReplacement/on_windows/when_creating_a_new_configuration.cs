// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_DesktopMcp.given;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.on_windows;

public class when_creating_a_new_configuration : given.a_broad_inheritable_dacl
{
    void Establish()
    {
        if (!OperatingSystem.IsWindows()) return;
        var probe = Path.Combine(_directory, "inherited.json");
        CreateBroadFile(probe);
        File.Delete(probe);
    }

    void Because()
    {
        if (OperatingSystem.IsWindows()) Save();
    }

    [windows_only.Fact]
    void should_publish_the_configuration_without_inheriting_extra_readers()
    {
        ReadContext().ShouldEqual(Replacement);
#pragma warning disable CA1416 // The Windows-only fact excludes other platforms during discovery.
        ShouldHaveOnlyCurrentUserAccess();
#pragma warning restore CA1416
        ShouldLeaveOnlyTheConfiguration();
    }
}
