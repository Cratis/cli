// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_another_process_changed_another_key : a_temp_project
{
    ProjectEnvironment _stale;

    async Task Establish()
    {
        var source = PassphraseSources.Fixed("p");
        _stale = ProjectEnvironment.Create(_environments, "production", "azurekeyvault://vault", source);
        var other = ProjectEnvironment.Open(_environments, "production", source);
        await other.SetAsync("a", "first", secret: false);
    }

    Task Because() => _stale.SetAsync("b", "second", secret: false);

    [Fact] void should_preserve_both_changes() => _environments.Load("production").Config.Values.Select(entry => entry.Value).ShouldContainOnly("first", "second");
    [Fact] void should_refresh_the_open_environment() => _stale.GetEntry("a").ShouldEqual(ConfigEntry.Plain("first"));
}
