// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayMcpRunner;

public class when_listing_bundled_authoring_tools : given.an_embedded_connection
{
    string[] _workspaceViews;
    string[] _tools;
    string _instructions;

    void Because()
    {
        Exchange("{}");
        _tools = [.. _responses[1].GetProperty("result").GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("name").GetString())];
        _instructions = _responses[0].GetProperty("result").GetProperty("instructions").GetString();
        var workspace = _responses[1].GetProperty("result").GetProperty("tools").EnumerateArray()
            .Single(tool => tool.GetProperty("name").GetString() == "read-workspace");
        _workspaceViews = [.. workspace.GetProperty("inputSchema").GetProperty("properties").GetProperty("view")
            .GetProperty("enum").EnumerateArray().Select(view => view.GetString())];
    }

    [Fact] void should_offer_model_note_reads() => _tools.ShouldContain("list-model-notes");
    [Fact] void should_offer_model_note_proposals() => _tools.ShouldContain("propose-model-notes");
    [Fact] void should_offer_reference_specification_execution() => _tools.ShouldContain("run-specifications");
    [Fact] void should_offer_whole_source_proposals() => _tools.ShouldContain("propose-source");
    [Fact] void should_retain_typed_ast_proposals() => _tools.ShouldContain("propose-ast");
    [Fact] void should_explain_whole_source_authoring_to_clients() => _instructions.ShouldContain("propose-source");
    [Theory]
    [InlineData("event-sources")]
    [InlineData("event-streams")]
    [InlineData("command-routes")]
    public void should_offer_the_workspace_view(string view) => _workspaceViews.ShouldContain(view);
}
