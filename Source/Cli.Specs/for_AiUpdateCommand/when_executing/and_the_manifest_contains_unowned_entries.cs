// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiUpdateCommand.when_executing;

[Collection(CliSpecsCollection.Name)]
public class and_the_manifest_contains_unowned_entries : for_AiCorpusSynchronizer.given.an_ownership_plan
{
    const string NoncanonicalEntry = "rules/./local.md";
    const string UnregisteredLink = ".pi/local.md";
    const string LocalContent = "# Local instructions";
    const string LinkTarget = "../.cratis/ai/rules/local.md";
    const string UpdatedRule = "# Updated shared rule";

    string _output = null!;
    int _exitCode;

    void Establish()
    {
        File.WriteAllText(Installed("local.md"), LocalContent);
        File.CreateSymbolicLink(Path.Combine(_project, UnregisteredLink), LinkTarget);
        var manifest = JsonNode.Parse(_originalManifest)!;
        manifest["Files"]!.AsArray().Add(JsonNode.Parse(FileEntry(NoncanonicalEntry)));
        manifest["Integrations"]!.AsArray().Add(JsonNode.Parse(LinkEntry(UnregisteredLink, LinkTarget, directory: false)));
        File.WriteAllText(ManifestPath, manifest.ToJsonString());
        File.WriteAllText(Path.Combine(_corpus, AiCorpusSynchronizer.ManagedRoot, "rules", "general.md"), UpdatedRule);
    }

    async Task Because()
    {
        await using var output = new StringWriter();
        var previousOutput = Console.Out;
        var previousDirectory = Directory.GetCurrentDirectory();
        try
        {
            Console.SetOut(output);
            Directory.SetCurrentDirectory(_project);
            _exitCode = await CliApp.Create().RunAsync(["ai", "update", "--source", _corpus, "-o", "json"], TestContext.Current.CancellationToken);
            _output = output.ToString();
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Console.SetOut(previousOutput);
        }
    }

    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_update_the_corpus_rule() => File.ReadAllText(Installed("general.md")).ShouldContain(UpdatedRule);
    [Fact] void should_preserve_the_unowned_file() => File.ReadAllText(Installed("local.md")).ShouldEqual(LocalContent);
    [Fact] void should_preserve_the_unregistered_link() => new FileInfo(Path.Combine(_project, UnregisteredLink)).LinkTarget.ShouldEqual(LinkTarget);

    [Theory]
    [InlineData(NoncanonicalEntry)]
    [InlineData(UnregisteredLink)]
    void should_warn_about_the_ignored_entry(string entry)
    {
        using var document = JsonDocument.Parse(_output);
        document.RootElement.GetProperty("warnings").EnumerateArray()
            .Any(warning => warning.GetString()!.Contains(entry, StringComparison.Ordinal)).ShouldBeTrue();
    }
}
