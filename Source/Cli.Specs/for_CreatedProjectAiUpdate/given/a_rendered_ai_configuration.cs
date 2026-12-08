// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;
using Cratis.Templating;
using Cratis.Templating.Configuration;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.given;

/// <summary>
/// A template that renders .cratis/ai.json into a folder below an existing install, rendered by the real renderer.
/// </summary>
public class a_rendered_ai_configuration : a_repository_with_an_ai_install
{
    protected InstantiationResult _creation = null!;

    protected void Render()
    {
        var root = Path.Combine(Path.GetTempPath(), "cratis-specs-aiupdate-template", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, ".template.config"));
        Directory.CreateDirectory(Path.Combine(root, ".cratis"));
        File.WriteAllText(Path.Combine(root, ".template.config", "template.json"), "{ \"name\": \"Spec\", \"shortName\": \"spec\", \"sources\": [ { \"exclude\": [\"**/.template.config/**\"] } ] }");
        File.WriteAllText(Path.Combine(root, ".cratis", "ai.json"), "{\"harnesses\":[\"pi\"],\"profiles\":[\"cratis/example\"],\"languages\":[]}");
        _creation = new TemplateInstantiator().Instantiate(
            TemplateConfigParser.ParseFile(Path.Combine(root, ".template.config", "template.json")),
            root,
            new InstantiationInputs("App", _app, new Dictionary<string, string>(), Force: true));
    }

    protected CreatedProjectAiUpdateResult Update() => CreatedProjectAiUpdate.Run(
        _creation.OutputRoot,
        _creation.CreatedFiles.Select(file => file.Path).ToHashSet(StringComparer.Ordinal),
        _creation.KeptExisting ?? [],
        _creation.CreatedFiles.Where(file => file.ReplacedExisting).Select(file => file.Path).ToHashSet(StringComparer.Ordinal));
}
