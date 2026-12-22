// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_the_provider_does_not_produce_a_report : given.a_generate_screenplay_command_with_a_report_file
{
    int _result;

    void Establish() => SavePreviousReport();

    async Task Because() => _result = await Execute();

    [Fact] void should_fail_validation() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_leave_the_existing_report_untouched() => File.ReadAllText(_reportPath).ShouldEqual(PreviousReport);
    [Fact] void should_report_the_missing_report_on_standard_error() => JsonElement.Parse(_standardError.ToString())
        .GetProperty("diagnostics").EnumerateArray().Single().GetProperty("code").GetString().ShouldEqual("CLI0019");
}
