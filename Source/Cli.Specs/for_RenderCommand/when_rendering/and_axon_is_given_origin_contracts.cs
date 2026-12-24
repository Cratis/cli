// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_axon_is_given_origin_contracts : given.an_origin_contracts_render
{
    int _exitCode;
    string _output = null!;

    void Establish()
    {
        _settings.Target = "axon";
        _settings.OriginContracts = [$"{Project}=Shipping/missing.json"];
    }

    async Task Because()
    {
        var (exitCode, stdout, stderr) = await Capture();
        _exitCode = exitCode;
        _output = stdout + stderr;
    }

    [Fact] void should_report_a_validation_error_instead_of_the_missing_file() => _exitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_refuse_the_option() => _output.ShouldContain("CLI-RENDER-040");
    [Fact] void should_not_recover() => _publication.DidNotReceive().Recover(Arg.Any<string>(), Arg.Any<CancellationToken>());
}
