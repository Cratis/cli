// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_another_command_holds_the_lock : a_temp_project
{
    ProjectEnvironment _environment;
    Exception _error;
    string _before;

    void Establish()
    {
        _environment = ProjectEnvironment.Create(_environments, "production", "azurekeyvault://vault", PassphraseSources.Fixed("p"));
        _before = FileText("production");
    }

    async Task Because()
    {
        using var held = EnvironmentLock.Acquire(_environments.StateDirectory);
        _error = await Catch.Exception(() => _environment.SetAsync("plain", "x", secret: false));
    }

    [Fact]
    void should_report_that_another_command_is_changing_the_project()
    {
        _error.ShouldBeOfExactType<EnvironmentException>();
        _error.Message.ShouldContain("Another cratis command");
    }

    [Fact] void should_leave_the_file_unchanged() => FileText("production").ShouldEqual(_before);
}
