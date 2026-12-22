// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_the_report_is_available_despite_a_generation_error : given.a_generate_screenplay_command_with_a_report_file
{
    int _result;

    void Establish() => GenerateWith(Report(CanonicalBytes), new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Error, "GEN0007", "Generation failed", null));

    async Task Because() => _result = await Execute();

    [Fact] void should_fail_validation() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_write_the_report() => File.ReadAllBytes(_reportPath).ShouldEqual([.. CanonicalBytes]);
    [Fact] void should_not_write_partial_source_to_standard_output() => _standardOutput.ToArray().ShouldBeEmpty();
}
