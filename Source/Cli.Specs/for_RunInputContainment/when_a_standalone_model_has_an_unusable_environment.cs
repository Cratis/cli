// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_a_standalone_model_has_an_unusable_environment : for_RunCommand.given.an_authenticated_model
{
    async Task Establish()
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "invoicing.play"), "domain Invoicing\n");
        Directory.CreateDirectory(_project.EnvironmentsDirectory);
        await File.WriteAllTextAsync(_project.PathFor("development"), "config: [\n");
    }

    async Task Because() => await Run(_folder, "--environment", "development", "--tag", "1.2.0").WaitAsync(TimeSpan.FromSeconds(20));

    [Unix.Fact] void should_start_a_standalone_stage() =>
        DockerArguments.ShouldContain($"{_folder}:/eventmodel:ro");
}
