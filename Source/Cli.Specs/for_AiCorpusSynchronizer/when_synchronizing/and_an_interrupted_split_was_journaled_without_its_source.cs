// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_an_interrupted_split_was_journaled_without_its_source : given.a_pi_corpus
{
    string _concern = null!;
    string _content = null!;

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".cratis", "ai", "rules"));
        File.WriteAllText(Installed("project.md"), "# Project\n\n## First\n\nOne.\n\n## Second\n\nTwo.\n");
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Configuration, "second.md");
        _concern = Path.Combine(Installed("project"), "first.md");
        _content = File.ReadAllText(_concern);
        var path = Path.Combine(_project, ".cratis", "ai.journal.json");
        var journal = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var operations = journal["Operations"]!.AsArray();
        operations.Remove(operations.Single(operation => operation!["Kind"]!.GetValue<string>() == "instructionsSource"));
        File.WriteAllText(path, journal.ToJsonString());
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);

    [Fact] void should_report_the_concern() => _result.Conflicts.Single().StartsWith(".cratis/ai/rules/project/first.md ", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_keep_the_concern() => File.ReadAllText(_concern).ShouldEqual(_content);
}
