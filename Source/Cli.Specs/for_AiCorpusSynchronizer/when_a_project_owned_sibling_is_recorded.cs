// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiCorpusSynchronizer;

public class when_a_project_owned_sibling_is_recorded : given.an_ownership_plan
{
    const string Destination = "rules/project-local/build.md";
    const string LocalContent = "# Local build instructions";
    string _localRule = null!;

    void Establish()
    {
        _localRule = Path.Combine(_project, AiCorpusSynchronizer.ManagedRoot, Destination);
        Directory.CreateDirectory(Path.GetDirectoryName(_localRule)!);
        File.WriteAllText(_localRule, LocalContent);
        var entry = new AiManagedFile(Destination, Destination, AiCorpusSynchronizer.Hash(LocalContent));
        var manifest = JsonNode.Parse(_originalManifest)!;
        manifest["Files"]!.AsArray().Add(JsonSerializer.SerializeToNode(entry));
        File.WriteAllText(ManifestPath, manifest.ToJsonString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_keep_the_local_rule_and_warn(bool uninstall)
    {
        var result = uninstall
            ? AiCorpusSynchronizer.Uninstall(_project, force: true)
            : AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, force: true);

        result.Conflicts.ShouldBeEmpty();
        File.ReadAllText(_localRule).ShouldEqual(LocalContent);
        result.Warnings!.Any(warning => warning.Contains(Destination, StringComparison.Ordinal)).ShouldBeTrue();
    }
}
