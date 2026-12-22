// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_the_output_paths_resolve_to_the_same_file : given.a_generate_screenplay_command
{
    bool _valid;

    void Establish()
    {
        _settings.File = "MyApp.play";
        _settings.ReportFile = Path.Combine(_folder, "unused", "..", "myapp.play");
    }

    void Because() => _valid = _settings.Validate().Successful;

    [Fact] void should_reject_the_output_paths() => _valid.ShouldBeFalse();
}
