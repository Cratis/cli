// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_the_state_directory_cannot_be_created : a_temp_project
{
    Exception _error;

    void Establish() => File.WriteAllText(_environments.StateDirectory, string.Empty);
    void Because() => _error = Catch.Exception(() => ProjectEnvironment.Create(_environments, "production", "azurekeyvault://vault", PassphraseSources.Fixed("p")));

    [Fact]
    void should_report_the_unwritable_state_directory()
    {
        _error.ShouldBeOfExactType<EnvironmentException>();
        _error.Message.ShouldContain(_environments.StateDirectory);
        _environments.Exists("production").ShouldBeFalse();
    }
}
