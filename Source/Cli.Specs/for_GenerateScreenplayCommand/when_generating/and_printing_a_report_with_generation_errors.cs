// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_printing_a_report_with_generation_errors : given.a_generate_screenplay_command_with_a_report_on_standard_output
{
    const string GenerationErrorCode = "GEN0007";
    int _result;

    void Establish() => GenerateWith(Report(CanonicalBytes), new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Error, GenerationErrorCode, "Failed", null));

    async Task Because() => _result = await Execute();

    [Fact] void should_fail_validation() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_print_the_report() => _standardOutput.ToArray().ShouldEqual([.. CanonicalBytes]);
    [Fact] void should_report_the_error_on_standard_error() => JsonElement.Parse(_standardError.ToString())
        .GetProperty("diagnostics").EnumerateArray().Single().GetProperty("code").GetString().ShouldEqual(GenerationErrorCode);
}
