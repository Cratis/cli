// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Render.Publication;

internal static class ArtifactPublicationRecovery
{
    public static bool Recover(string destination, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        destination = Path.GetFullPath(destination);
        if (!Directory.Exists(destination))
        {
            return false;
        }

        var journal = ArtifactPublicationStorage.ReadJournal(destination);
        if (journal is null)
        {
            return CleanupAbandonedStaging(destination);
        }

        Validate(journal);

        // Refuse before any restore: an unidentified entry must leave every file and the manifest as found.
        ArtifactPublicationStorage.VerifyControl(destination, journal);
        if (journal.ManifestPublished || !journal.BackupsComplete)
        {
            ArtifactPublicationStorage.Cleanup(destination, journal);
            return true;
        }

        foreach (var operation in journal.Operations)
        {
            ArtifactPublicationStorage.EnsureSafePath(destination, operation.Path);
            ArtifactPublicationRemovals.VerifyBackup(destination, operation);
        }

        foreach (var operation in journal.Operations.Reverse())
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArtifactPublicationStorage.EnsureSafePath(destination, operation.Path);
            RestoreOperation(destination, operation);
        }

        RestoreManifest(destination, journal.PreviousManifestJson);
        ArtifactPublicationStorage.Cleanup(destination, journal);
        return true;
    }

    /// <summary>
    /// Refuses to continue under <c language="text">--keep-scaffold-edits</c> while an interrupted publication awaits recovery,
    /// because recovery would restore or delete files the user edited since the interruption before they could be kept.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <exception cref="UnsafeArtifactPublication">An interrupted publication is pending.</exception>
    public static void RefuseWhilePending(string destination)
    {
        if (ArtifactPublicationStorage.HasPendingRecovery(Path.GetFullPath(destination)))
        {
            throw new UnsafeArtifactPublication(
                "An interrupted publication needs recovery, and recovery would overwrite files edited since the interruption before --keep-scaffold-edits could keep them.",
                null,
                "Render again without --keep-scaffold-edits to recover first (save any edits you want to keep elsewhere), then render with --keep-scaffold-edits.");
        }
    }

    static bool CleanupAbandonedStaging(string destination)
    {
        if (!Directory.Exists(ArtifactPublicationStorage.ControlPath(destination)))
        {
            return false;
        }

        if (!File.Exists(ArtifactPublicationStorage.ManifestPath(destination)))
        {
            throw new UnsafeArtifactPublication("An unmanaged .cratis-render control directory already exists.");
        }

        // Without a journal nothing but the ignore file is identified; any other entry is refused, never deleted.
        ArtifactPublicationStorage.Cleanup(destination, null);
        return true;
    }

    static void RestoreOperation(string destination, ArtifactOperation operation)
    {
        var path = ArtifactPublicationStorage.ArtifactPath(destination, operation.Path);
        if (operation.Applied is not null)
        {
            RestoreOwned(destination, operation, path);
            return;
        }

        if (operation.ExpectedSha256 is not null && File.Exists(path))
        {
            // A required removal that is still present was never deleted; keep it, including any edit made since.
            return;
        }

        if (operation.HadPrevious)
        {
            var backup = ArtifactPublicationStorage.BackupPath(destination, operation.Path);
            if (!File.Exists(backup))
            {
                throw new UnsafeArtifactPublication($"Recovery backup for '{operation.Path}' is missing.");
            }

            ArtifactPublicationStorage.CopyAtomic(backup, path);
            ExecutableArtifacts.Apply(path, operation.Path);
        }
        else if (operation.Kind == ArtifactOperationKind.Write && File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Rolls back one operation of a journal that tracks ownership: only an operation the transaction began, and only while the file still
    /// holds what the transaction put there (or nothing), so a file the render never wrote or the user edited since is kept.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="operation">The journaled operation.</param>
    /// <param name="path">The full artifact path.</param>
    /// <exception cref="UnsafeArtifactPublication">The backup needed to restore the file is missing.</exception>
    static void RestoreOwned(string destination, ArtifactOperation operation, string path)
    {
        if (operation.Applied != true)
        {
            return;
        }

        var backup = ArtifactPublicationStorage.BackupPath(destination, operation.Path);
        if (operation.Kind == ArtifactOperationKind.Delete)
        {
            if (!File.Exists(path) && File.Exists(backup))
            {
                ArtifactPublicationStorage.WriteDurable(path, File.ReadAllBytes(backup), false);
                ExecutableArtifacts.Apply(path, operation.Path);
            }

            return;
        }

        if (File.Exists(path))
        {
            var current = ArtifactPublicationStorage.Hash(path);
            var staged = ArtifactPublicationStorage.StagingPath(destination, operation.Path);
            if (!File.Exists(staged) || !string.Equals(current, ArtifactPublicationStorage.Hash(staged), StringComparison.Ordinal))
            {
                return;
            }

            File.Delete(path);
        }

        if (operation.HadPrevious)
        {
            if (!File.Exists(backup))
            {
                throw new UnsafeArtifactPublication($"Recovery backup for '{operation.Path}' is missing.");
            }

            ArtifactPublicationStorage.WriteDurable(path, File.ReadAllBytes(backup), false);
            ExecutableArtifacts.Apply(path, operation.Path);
        }
    }

    static void RestoreManifest(string destination, string? previousManifest)
    {
        var path = ArtifactPublicationStorage.ManifestPath(destination);
        if (previousManifest is null)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        else
        {
            ArtifactPublicationStorage.WriteDurable(path, previousManifest);
        }
    }

    static void Validate(ArtifactPublicationJournal journal)
    {
        if (journal.SchemaVersion != ArtifactPublicationJournal.CurrentSchemaVersion ||
            (journal.NextManifest.SchemaVersion != ArtifactManifest.CurrentSchemaVersion && journal.NextManifest.SchemaVersion != "1") ||
            journal.Operations.Any(_ => !Enum.IsDefined(_.Kind) || string.IsNullOrWhiteSpace(_.Path)) ||
            journal.Operations.Select(_ => _.Path).Distinct(StringComparer.Ordinal).Count() != journal.Operations.Count)
        {
            throw new UnsafeArtifactPublication("The publication journal schema requires an explicit migration.");
        }
    }
}
