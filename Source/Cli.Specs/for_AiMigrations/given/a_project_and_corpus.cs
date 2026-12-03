// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiMigrations.given;

public class a_project_and_corpus : Specification
{
    protected const string Application = "cratis/application";
    protected const string Arc = "cratis/migrate/arc-24-to-25";
    protected const string Chronicle = "cratis/migrate/chronicle-15-to-16";
    protected const string NextArc = "cratis/migrate/arc-25-to-26";
    protected const string Retired = "cratis/migrate/arc-23-to-24";
    protected const string Unknown = "cratis/unknown";
    protected string _project = null!;
    protected string _corpus = null!;
    protected string ConfigurationPath => Path.Combine(_project, ".cratis", "ai.json");
    protected string CatalogPath => Path.Combine(_corpus, AiCorpusSynchronizer.ManagedRoot, "profile-catalog.json");

    void Establish()
    {
        _project = Directory.CreateTempSubdirectory("cratis-ai-migration-project-").FullName;
        _corpus = Directory.CreateTempSubdirectory("cratis-ai-migration-corpus-").FullName;
        Directory.CreateDirectory(Path.Combine(_project, ".cratis"));
        var managed = Directory.CreateDirectory(Path.Combine(_corpus, AiCorpusSynchronizer.ManagedRoot)).FullName;
        File.WriteAllText(Path.Combine(managed, "manifest.json"), $$$$"""
            {"profiles":["{{{{Application}}}}","{{{{Arc}}}}","{{{{NextArc}}}}","{{{{Chronicle}}}}"],"harnesses":["pi"],"languages":["csharp"]}
            """);
        File.WriteAllText(CatalogPath,
            """{"publicProfiles":[""" +
            $$"""{"id":"{{Application}}"},""" +
            $$$$"""{"id":"{{{{Arc}}}}","availableTargets":["arc-upgrade"],"migration":{"product":"arc","from":24,"to":25,"packages":{"nuget":["Cratis.Arc","Cratis"],"npm":["@cratis/arc"]}}},""" +
            $$$$"""{"id":"{{{{NextArc}}}}","migration":{"product":"arc","from":25,"to":26,"packages":{"nuget":["Cratis.Arc"],"npm":["@cratis/arc"]}}},""" +
            $$$"""{"id":"{{{Chronicle}}}","migration":{"product":"chronicle","from":15,"to":16}}""" + "]}");
        var skill = Directory.CreateDirectory(Path.Combine(managed, "skills", "arc-upgrade"));
        File.WriteAllText(Path.Combine(skill.FullName, "SKILL.md"), "# Arc upgrade guidance");
    }

    protected void SaveSelection(params string[] profiles) => File.WriteAllText(ConfigurationPath, JsonSerializer.Serialize(new
    {
        harnesses = new[] { "pi" },
        profiles,
        languages = new[] { "csharp" },
        mcpServers = new { example = new { root = "models" } },
        custom = new { keep = true }
    }));

    protected JsonObject SavedDocument() => JsonNode.Parse(File.ReadAllText(ConfigurationPath))!.AsObject();

    protected void WriteProjectFile(string relativePath, string contents)
    {
        var path = Path.Combine(_project, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    protected async Task<(int ExitCode, string Output, string Error)> Run(params string[] arguments)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var previousOutput = Console.Out;
        var previousError = Console.Error;
        var previousDirectory = Directory.GetCurrentDirectory();
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Directory.SetCurrentDirectory(_project);
            var exitCode = await CliApp.Create().RunAsync(["ai", .. arguments, "--source", _corpus, "-o", "json"], TestContext.Current.CancellationToken);
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Console.SetError(previousError);
            Console.SetOut(previousOutput);
        }
    }

    void Destroy()
    {
        Directory.Delete(_corpus, recursive: true);
        Directory.Delete(_project, recursive: true);
    }
}
