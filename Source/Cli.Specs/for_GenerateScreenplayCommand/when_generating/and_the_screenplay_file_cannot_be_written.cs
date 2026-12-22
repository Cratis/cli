// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_the_screenplay_file_cannot_be_written : given.a_generate_screenplay_command_with_a_report_on_standard_output
{
    Exception _error;

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_folder, _settings.File!));
        GenerateWith(Report(CanonicalBytes));
    }

    async Task Because() => _error = await Catch.Exception(() => Execute());

    [Fact] void should_fail() => _error.ShouldNotBeNull();
    [Fact] void should_not_print_the_report() => _standardOutput.ToArray().ShouldBeEmpty();
}
