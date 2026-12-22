// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_writing_a_report_to_a_file : given.a_generate_screenplay_command_with_a_report_file
{
    int _result;

    void Establish()
    {
        SavePreviousReport();
        _settings.MinSeverity = "error";
        GenerateWith(Report(CanonicalBytes), new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Warning, "GEN0004", "Artifact omitted", null));
    }

    async Task Because() => _result = await Execute();

    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Fact] void should_overwrite_the_report_with_the_canonical_bytes() => File.ReadAllBytes(_reportPath).ShouldEqual([.. CanonicalBytes]);
    [Fact] void should_write_only_the_screenplay_to_standard_output() => _standardOutput.ToArray().ShouldEqual(Encoding.UTF8.GetBytes(GeneratedSource));
    [Fact] void should_leave_standard_error_as_one_json_payload() => JsonElement.Parse(_standardError.ToString()).GetProperty("diagnostics").GetArrayLength().ShouldEqual(0);
}
