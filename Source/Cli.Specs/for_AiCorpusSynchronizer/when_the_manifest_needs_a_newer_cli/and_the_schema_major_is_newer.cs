// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_the_manifest_needs_a_newer_cli;

public class and_the_schema_major_is_newer : given.a_corpus_and_a_local_plugin
{
    Exception? _exception;
    byte[] _before;

    void Establish()
    {
        Install();
        var manifest = JsonNode.Parse(File.ReadAllText(ManifestPath))!.AsObject();
        manifest["SchemaVersion"] = "3.0";
        File.WriteAllText(ManifestPath, manifest.ToJsonString());
        _before = File.ReadAllBytes(ManifestPath);
    }

    void Because() => _exception = Catch.Exception(() => Update());

    [Fact]
    void should_refuse_with_an_upgrade_message()
    {
        _exception.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        _exception!.Message.ShouldContain("cratis update");
    }

    [Fact] void should_keep_the_plugin_skill() => File.Exists(ManagedReview).ShouldBeTrue();
    [Fact] void should_leave_the_manifest_unchanged() => File.ReadAllBytes(ManifestPath).ShouldEqual(_before);
}
