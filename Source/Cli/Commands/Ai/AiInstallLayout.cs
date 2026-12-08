// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>
/// The entries a Cratis AI install keeps directly inside <c language="text">.cratis</c>, derived from the
/// paths the synchronizer itself writes so there is no second list to fall out of date.
/// </summary>
static class AiInstallLayout
{
    /// <summary>Gets the names of the entries directly inside <c language="text">.cratis</c> that belong to the install.</summary>
    internal static IReadOnlySet<string> CratisFolderEntries { get; } = new HashSet<string>(
        new[]
        {
            AiCorpusSynchronizer.ConfigurationPath,
            AiCorpusSynchronizer.ManifestPath,
            AiCorpusSynchronizer.ManagedRoot,
            AiSyncJournal.RelativePath,
            AiSyncJournal.LockPath,
            AiSyncJournal.IgnorePath
        }.Select(path => path.Split('/')[1]),
        StringComparer.Ordinal);
}
