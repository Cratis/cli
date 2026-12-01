// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

/// <summary>
/// An interrupted synchronization whose journal was replaced by one nobody wrote, naming a file outside the project.
/// </summary>
public class a_crafted_journal : a_synchronization_interrupted_after_the_first_asset
{
    protected const string VictimContent = "# Not part of the project";
    protected string _victim = null!;
    protected string _crafted = null!;
    protected Exception _error = null!;
    IReadOnlyDictionary<string, string> _before = null!;

    protected string VictimHash => AiCorpusSynchronizer.Hash(VictimContent);
    protected bool NothingChanged => File.ReadAllText(_victim) == VictimContent && File.ReadAllText(Journal) == _crafted && Fingerprint().SequenceEqual(_before);

    void Establish()
    {
        _victim = $"{_project}-victim.md";
        File.WriteAllText(_victim, VictimContent);
    }

    protected void Craft(string operations)
    {
        _crafted = $"{{\"Version\":1,\"Operations\":[{operations}]}}";
        File.WriteAllText(Journal, _crafted);
        _before = Fingerprint();
    }

    protected void Synchronize() => _error = Catch.Exception(() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, force: true));

    void Destroy() => File.Delete(_victim);
}
