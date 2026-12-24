// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_stage_refuses_the_second_origin_contracts : given.an_origin_contracts_render
{
    const string Second = $"{Project}=Shipping/second.json";
    int _exitCode;
    string _output = null!;

    void Establish()
    {
        Write("Shipping/second.json", "{}");
        _settings.OriginContracts = [Value, Second];
    }

    async Task Because()
    {
        var (exitCode, stdout, stderr) = await Capture();
        _exitCode = exitCode;
        _output = stdout + stderr;
    }

    [Fact] void should_report_a_validation_error() => _exitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_keep_the_code_from_stage() => _output.ShouldContain("STAGE-PLAN-035");
    [Fact] void should_quote_the_refused_value() => _output.ShouldContain(Second);
    [Fact] void should_not_quote_the_accepted_value() => _output.Contains(Value, StringComparison.Ordinal).ShouldBeFalse();
}
