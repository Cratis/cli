// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CreatedProjectAiUpdate.given;

/// <summary>
/// A git repository carrying a real install written by the AI synchronizer from a small fixture corpus
/// (the base class's _project is the repository root), with a folder App holding the
/// ai.json the template would render there.
/// </summary>
[Collection(CliSpecsCollection.Name)]
public class a_repository_with_an_ai_install : for_AiCorpusSynchronizer.given.a_pi_corpus
{
    protected string _app = null!;
    protected string _rendered = null!;
    string? _previous;

    void Establish()
    {
        _previous = Environment.CurrentDirectory;
        Directory.CreateDirectory(Path.Combine(_project, ".git"));
        Commands.Ai.AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
        _app = Directory.CreateDirectory(Path.Combine(_project, "App")).FullName;
        Directory.CreateDirectory(Path.Combine(_app, ".cratis"));
        _rendered = Path.Combine(_app, ".cratis", "ai.json");
        File.WriteAllText(_rendered, "{\"harnesses\":[\"pi\",\"claude\"],\"profiles\":[\"cratis/example\",\"cratis/application\"],\"languages\":[]}");
    }

    void Destroy() => Environment.CurrentDirectory = _previous!;
}
