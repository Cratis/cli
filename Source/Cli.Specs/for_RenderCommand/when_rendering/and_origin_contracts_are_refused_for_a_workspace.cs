// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_origin_contracts_are_refused_for_a_workspace : given.a_workspace_render_command
{
    int _result;

    void Establish()
    {
        WriteWorkspace(CreateWorkspace());
        _settings.OriginContracts = [$"{Path.Combine(_folder, "Missing.csproj")}={Path.Combine(_folder, "missing.json")}"];
    }

    async Task Because() => _result = await Execute();

    [Fact] void should_report_not_found() => _result.ShouldEqual(ExitCodes.NotFound);
    [Fact] void should_not_compile() => _documentSets.ShouldBeEmpty();
    [Fact] Task should_not_recover_or_publish() => AssertNoPublication();
}
