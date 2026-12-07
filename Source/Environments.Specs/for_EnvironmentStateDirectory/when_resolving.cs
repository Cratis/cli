// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_EnvironmentStateDirectory;

public class when_resolving
{
    static readonly string _home = Path.Combine(Path.GetTempPath(), "user");
    static readonly string _localAppData = Path.Combine(_home, "AppData", "Local");
    static readonly string _project = Path.Combine(Path.GetTempPath(), "project");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void should_prefer_the_absolute_xdg_override_on_each_platform(int platform)
    {
        var xdg = Path.Combine(_home, "custom-state");
        Path.GetDirectoryName(Resolve(_project, xdg, platform)).ShouldEqual(Path.Combine(xdg, "cratis"));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, null)]
    [InlineData(2, null)]
    [InlineData(2, "relative/state")]
    public void should_use_the_platform_default_without_an_absolute_override(int platform, string? xdg)
    {
        var expected = (EnvironmentStateDirectory.Platform)platform switch
        {
            EnvironmentStateDirectory.Platform.Windows => _localAppData,
            EnvironmentStateDirectory.Platform.MacOS => Path.Combine(_home, "Library", "Application Support"),
            _ => Path.Combine(_home, ".local", "state")
        };
        Path.GetDirectoryName(Resolve(_project, xdg, platform)).ShouldEqual(Path.Combine(expected, "cratis"));
    }

    [Fact] void should_ignore_a_trailing_separator_on_the_project_root() => Resolve(_project + Path.DirectorySeparatorChar).ShouldEqual(Resolve(_project));
    [Fact] void should_distinguish_project_roots() => Resolve(_project + "-other").ShouldNotEqual(Resolve(_project));
    [Fact] void should_have_a_short_lowercase_hex_key() => Assert.Matches("^[0-9a-f]{16}$", Path.GetFileName(Resolve(_project)));
    [Fact] void should_refuse_to_store_state_under_cratis() => Catch.Exception(() => Resolve(_project, Path.Combine(_project, ".cratis", "state"))).ShouldBeOfExactType<EnvironmentException>();

    static string Resolve(string project, string? xdg = null, int platform = 2) =>
        EnvironmentStateDirectory.For(project, name => name == "XDG_STATE_HOME" ? xdg : null, _home, _localAppData, (EnvironmentStateDirectory.Platform)platform);
}
