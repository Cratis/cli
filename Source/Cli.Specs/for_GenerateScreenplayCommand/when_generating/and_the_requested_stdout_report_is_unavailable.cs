// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Generation;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class and_the_requested_stdout_report_is_unavailable : given.a_generate_screenplay_command_with_a_report_on_standard_output
{
    [Theory]
    [InlineData(false, "CLI0019")]
    [InlineData(true, "GEN0040")]
    public async Task should_fail_without_printing_a_report(bool refused, string code)
    {
        GenerateWith(refused ? Report([], new GenerationDiagnostic
        {
            Code = code,
            Severity = GenerationDiagnosticSeverity.Warning,
            Message = "Report refused"
        }) : null);

        (await Execute()).ShouldEqual(ExitCodes.ValidationError);

        _standardOutput.ToArray().ShouldBeEmpty();
        _consoleOutput.ToString().ShouldBeEmpty();
        var diagnostic = JsonElement.Parse(_standardError.ToString()).GetProperty("diagnostics").EnumerateArray().Single();
        diagnostic.GetProperty("code").GetString().ShouldEqual(code);
        diagnostic.GetProperty("severity").GetString().ShouldEqual("error");
    }
}
