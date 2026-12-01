// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

/// <summary>
/// A first installation that died after writing one corpus file, before the ownership manifest existed.
/// </summary>
public class a_synchronization_interrupted_after_the_first_asset : a_pi_corpus
{
    protected bool _onlyTheFirstAssetWasWritten;
    protected string FirstAsset => Path.Combine(_project, ".cratis", "ai", "agents", "screenplay-modeler.md");
    protected string Journal => Path.Combine(_project, ".cratis", "ai.journal.json");

    void Establish()
    {
        Interrupt(_project, _corpus, Configuration, Path.Combine("rules", "general.md"));
        _onlyTheFirstAssetWasWritten = File.Exists(FirstAsset) && !File.Exists(Installed("general.md")) && !File.Exists(Path.Combine(_project, ".cratis", "ai.manifest.json"));
    }

    /// <summary>Synchronizes until the first write to a path with the given ending, where the process is taken to have died.</summary>
    /// <param name="project">The consuming project.</param>
    /// <param name="corpus">The corpus to install.</param>
    /// <param name="configuration">The selection to install.</param>
    /// <param name="pathEnding">The end of the path whose write never happens.</param>
    protected internal static void Interrupt(string project, string corpus, AiConfiguration configuration, string pathEnding)
    {
        var operations = new AiFileOperations(false)
        {
            ObserveDestination = (operation, path) =>
            {
                if (operation == "write" && path.EndsWith(pathEnding, StringComparison.Ordinal)) throw new IOException("Interrupted.");
            }
        };
        Catch.Exception(() => AiCorpusSynchronizer.Synchronize(project, corpus, configuration, new AiCorpusExecution(false, operations))).ShouldBeOfExactType<IOException>();
    }

    protected IReadOnlyDictionary<string, string> Fingerprint() => Directory.EnumerateFiles(_project, "*", SearchOption.AllDirectories)
        .ToDictionary(path => Path.GetRelativePath(_project, path), File.ReadAllText, StringComparer.Ordinal);
}
