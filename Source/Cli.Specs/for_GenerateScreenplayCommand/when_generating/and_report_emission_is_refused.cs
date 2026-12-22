// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Generation;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_report_emission_is_refused : given.a_generate_screenplay_command_with_a_report_file
{
    const string RefusalCode = "GEN0040";
    int _result;

    void Establish()
    {
        SavePreviousReport();
        GenerateWith(Report([], new GenerationDiagnostic
        {
            Code = RefusalCode,
            Severity = GenerationDiagnosticSeverity.Warning,
            Message = "Report refused"
        }));
    }

    async Task Because() => _result = await Execute();

    [Fact] void should_fail_validation() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_leave_the_existing_report_untouched() => File.ReadAllText(_reportPath).ShouldEqual(PreviousReport);
    [Fact] void should_not_write_the_screenplay_to_standard_output() => _standardOutput.ToArray().ShouldBeEmpty();

    [Fact]
    void should_report_the_refusal_as_an_error_on_standard_error()
    {
        var diagnostic = JsonElement.Parse(_standardError.ToString()).GetProperty("diagnostics").EnumerateArray().Single();
        diagnostic.GetProperty("code").GetString().ShouldEqual(RefusalCode);
        diagnostic.GetProperty("severity").GetString().ShouldEqual("error");
    }
}
