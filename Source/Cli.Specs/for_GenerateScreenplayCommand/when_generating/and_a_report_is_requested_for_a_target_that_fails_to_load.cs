// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_a_report_is_requested_for_a_target_that_fails_to_load : given.a_generate_screenplay_command_with_a_report_file
{
    int _result;

    void Establish()
    {
        SavePreviousReport();
        GenerateWith(null, new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Error, ScreenplayDiagnosticCodes.NoCompilation, "No compilation", null));
    }

    async Task Because() => _result = await Execute();

    [Fact] void should_fail_validation() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_leave_the_existing_report_untouched() => File.ReadAllText(_reportPath).ShouldEqual(PreviousReport);
    [Fact] void should_report_only_the_load_failure() => JsonElement.Parse(_standardError.ToString())
        .GetProperty("diagnostics").EnumerateArray().Single().GetProperty("code").GetString().ShouldEqual(ScreenplayDiagnosticCodes.NoCompilation);
}
