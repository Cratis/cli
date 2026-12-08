// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.Commands.Render.Publication;

/// <summary>
/// Publishes complete artifact plans through staging, backups, a durable journal, and a manifest-last commit.
/// </summary>
/// <param name="observer">The publication checkpoint observer.</param>
internal sealed class ArtifactPublisher(IArtifactPublicationObserver observer) : IArtifactPublication
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArtifactPublisher"/> class.
    /// </summary>
    public ArtifactPublisher()
        : this(new ArtifactPublicationObserver())
    {
    }

    /// <inheritdoc/>
    public Task<bool> Recover(string destination, CancellationToken cancellationToken) =>
        Task.FromResult(ArtifactPublicationRecovery.Recover(destination, cancellationToken));

    /// <inheritdoc/>
    public Task<ArtifactPublicationCheckResult> Check(ArtifactPublicationRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Path.GetFullPath(request.Destination);
        var recoveryPending = ArtifactPublicationStorage.HasPendingRecovery(destination);
        var analysis = ArtifactPublicationPreparation.Analyze(request with { Destination = destination });
        var verdicts = analysis.Verdicts.ToList();
        if (recoveryPending)
        {
            verdicts.Insert(0, new(null, "refused", null, null, "An interrupted publication needs recovery; run render without --check."));
        }

        var prepared = analysis.Prepared;
        var manifest = prepared is null ? null : new ArtifactPublicationManifestReceipt(
            prepared.BaseManifestSha256,
            ArtifactPublicationStorage.Hash(new UTF8Encoding(false).GetBytes(ArtifactPublicationStorage.Serialize(prepared.Manifest))));
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(new ArtifactPublicationCheckResult(
            verdicts.Count(_ => _.Kind == "write"),
            verdicts.Count(_ => _.Kind == "delete"),
            verdicts.Count(_ => _.Kind == "unchanged"),
            verdicts.Count(_ => _.Kind == "refused"),
            recoveryPending,
            new(verdicts, manifest)
            {
                Scope = request.Selection?.Receipt,
                OutsideScope = request.Selection?.OutsideScope(request.SemanticAddresses),
                Orphaned = request.Selection is null ? null : prepared?.Orphaned ?? [],
                Kept = prepared is { Kept.Count: > 0 } ? prepared.Kept : null
            })
        {
            Artifacts = prepared?.PlannedArtifacts.Count ?? request.Plan.Artifacts.Length,
            Guidance = analysis.Guidance
        });
    }

    /// <inheritdoc/>
    public async Task<ArtifactPublicationResult> Publish(
        ArtifactPublicationRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Path.GetFullPath(request.Destination);
        var destinationExisted = Directory.Exists(destination);
        if (request.KeepScaffoldEdits)
        {
            ArtifactPublicationRecovery.RefuseWhilePending(destination);
        }

        // Under --keep-scaffold-edits recovery never runs here: a journal that appears after the check above would
        // otherwise be rolled back over edits. The exclusive control directory below refuses instead.
        var recovered = !request.KeepScaffoldEdits && await Recover(destination, cancellationToken);
        var journalWritten = false;
        var staged = false;
        try
        {
            var prepared = ArtifactPublicationPreparation.Prepare(request with { Destination = destination });
            cancellationToken.ThrowIfCancellationRequested();

            // The journal names every path before the first staged write, inside a control directory only this run created.
            var journal = new ArtifactPublicationJournal(
                ArtifactPublicationJournal.CurrentSchemaVersion,
                false,
                false,
                prepared.PreviousManifestJson,
                prepared.Manifest,
                request.KeepScaffoldEdits ? [.. prepared.Operations.Select(_ => _ with { Applied = false })] : prepared.Operations);
            ArtifactPublicationStorage.CreateControlDirectory(destination, ArtifactPublicationStorage.Serialize(journal));
            journalWritten = true;
            Stage(destination, prepared, cancellationToken);
            staged = true;
            cancellationToken.ThrowIfCancellationRequested();
            observer.OnCheckpoint(ArtifactPublicationCheckpoint.JournalWritten);

            Backup(destination, prepared.Operations, prepared.Guarded, cancellationToken);
            journal = journal with { BackupsComplete = true };
            WriteJournal(destination, journal);
            observer.OnCheckpoint(ArtifactPublicationCheckpoint.BackupsCompleted);

            if (request.KeepScaffoldEdits)
            {
                journal = ApplyOwned(destination, prepared, journal, observer, cancellationToken);
            }
            else
            {
                Apply(destination, prepared, observer, cancellationToken);
            }
            RepairExecutableScripts(destination, prepared);
            cancellationToken.ThrowIfCancellationRequested();
            var manifestBytes = new UTF8Encoding(false).GetBytes(ArtifactPublicationStorage.Serialize(prepared.Manifest));
            ArtifactPublicationStorage.WriteDurable(
                ArtifactPublicationStorage.ManifestPath(destination),
                manifestBytes);
            journal = journal with { ManifestPublished = true };
            WriteJournal(destination, journal);
            observer.OnCheckpoint(ArtifactPublicationCheckpoint.ManifestPublished);
            ArtifactPublicationStorage.Cleanup(destination, journal);

            return new(
                prepared.Operations.Count(_ => _.Kind == ArtifactOperationKind.Write),
                prepared.Operations.Count(_ => _.Kind == ArtifactOperationKind.Delete),
                prepared.Unchanged,
                new(prepared.Changes, new(prepared.BaseManifestSha256, ArtifactPublicationStorage.Hash(manifestBytes)))
                {
                    Scope = request.Selection?.Receipt,
                    OutsideScope = request.Selection?.OutsideScope(request.SemanticAddresses),
                    Orphaned = request.Selection is null ? null : prepared.Orphaned,
                    Kept = prepared.Kept.Count > 0 ? prepared.Kept : null,
                    Untouched = CustomizationLocations.Untouched(destination, request.Target, prepared.Operations) is { Count: > 0 } untouched ? untouched : null
                },
                recovered);
        }
        catch (UnsafeArtifactPublication refusal) when (journalWritten &&
            string.Equals(refusal.DiagnosticCode, ArtifactPublicationRemovals.RefusalCode, StringComparison.Ordinal))
        {
            // A removal refused mid-publication: roll back what was already applied instead of waiting for the next render.
            ArtifactPublicationRecovery.Recover(destination, CancellationToken.None);
            throw;
        }
        catch
        {
            if (!staged)
            {
                if (journalWritten)
                {
                    ArtifactPublicationRecovery.Recover(destination, CancellationToken.None);
                }

                RemoveEmptyNewDestination(destination, destinationExisted);
            }

            throw;
        }
    }

    static void Stage(
        string destination,
        PreparedArtifactPublication prepared,
        CancellationToken cancellationToken)
    {
        foreach (var operation in prepared.Operations.Where(_ => _.Kind == ArtifactOperationKind.Write))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArtifactPublicationStorage.WriteControlFile(
                destination,
                ArtifactPublicationStorage.StagingPath(destination, operation.Path),
                prepared.PlannedArtifacts[operation.Path].Bytes.AsSpan());
        }
    }

    static void Backup(
        string destination,
        IReadOnlyList<ArtifactOperation> operations,
        IReadOnlyDictionary<string, string?> guarded,
        CancellationToken cancellationToken)
    {
        foreach (var operation in operations.Where(_ => _.HadPrevious))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bytes = File.ReadAllBytes(ArtifactPublicationStorage.ArtifactPath(destination, operation.Path));
            if (guarded.TryGetValue(operation.Path, out var analyzed) &&
                !string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(), analyzed, StringComparison.Ordinal))
            {
                Changed(destination, operation.Path);
            }

            ArtifactPublicationStorage.WriteControlFile(
                destination,
                ArtifactPublicationStorage.BackupPath(destination, operation.Path),
                bytes);
            ArtifactPublicationRemovals.VerifyBackup(destination, operation);
        }
    }

    static void Apply(
        string destination,
        PreparedArtifactPublication prepared,
        IArtifactPublicationObserver observer,
        CancellationToken cancellationToken)
    {
        foreach (var operation in prepared.Operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = ArtifactPublicationStorage.ArtifactPath(destination, operation.Path);
            if (operation.Kind == ArtifactOperationKind.Write)
            {
                ArtifactPublicationStorage.CopyAtomic(
                    ArtifactPublicationStorage.StagingPath(destination, operation.Path),
                    path);
                ExecutableArtifacts.Apply(path, operation.Path);
            }
            else if (File.Exists(path))
            {
                ArtifactPublicationRemovals.VerifyBeforeDelete(operation, path);
                File.Delete(path);
            }

            observer.OnCheckpoint(ArtifactPublicationCheckpoint.OperationApplied);
        }
    }

    /// <summary>
    /// Applies the operations under <c language="text">--keep-scaffold-edits</c>. Each operation is journaled as owned before it starts, new files are created without
    /// clobbering, and a guarded file is first moved aside and verified, so an edit made at any point is kept and never overwritten or deleted.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="prepared">The prepared publication.</param>
    /// <param name="journal">The current journal.</param>
    /// <param name="observer">The checkpoint observer.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The journal recording every applied operation.</returns>
    /// <exception cref="UnsafeArtifactPublication">A file changed after analysis.</exception>
    static ArtifactPublicationJournal ApplyOwned(
        string destination,
        PreparedArtifactPublication prepared,
        ArtifactPublicationJournal journal,
        IArtifactPublicationObserver observer,
        CancellationToken cancellationToken)
    {
        foreach (var operation in prepared.Operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            journal = journal with { Operations = [.. journal.Operations.Select(_ => _.Path == operation.Path ? _ with { Applied = true } : _)] };
            WriteJournal(destination, journal);
            var path = ArtifactPublicationStorage.ArtifactPath(destination, operation.Path);
            var guarded = prepared.Guarded.TryGetValue(operation.Path, out var analyzed);
            if (guarded && analyzed is null && File.Exists(path))
            {
                Changed(destination, operation.Path);
            }

            if (guarded && File.Exists(path))
            {
                var displaced = ArtifactPublicationStorage.BackupPath(destination, operation.Path);
                File.Move(path, displaced, true);
                if (!string.Equals(ArtifactPublicationStorage.Hash(displaced), analyzed, StringComparison.Ordinal))
                {
                    RestoreDisplaced(displaced, path);
                    Changed(destination, operation.Path);
                }
            }

            if (operation.Kind == ArtifactOperationKind.Write)
            {
                var bytes = File.ReadAllBytes(ArtifactPublicationStorage.StagingPath(destination, operation.Path));
                if (operation.HadPrevious && !guarded)
                {
                    ArtifactPublicationStorage.WriteDurable(path, bytes);
                }
                else
                {
                    try
                    {
                        ArtifactPublicationStorage.WriteDurable(path, bytes, false);
                    }
                    catch (IOException) when (File.Exists(path))
                    {
                        Changed(destination, operation.Path);
                    }
                }

                ExecutableArtifacts.Apply(path, operation.Path);
            }
            else if (!guarded && File.Exists(path))
            {
                ArtifactPublicationRemovals.VerifyBeforeDelete(operation, path);
                File.Delete(path);
            }

            observer.OnCheckpoint(ArtifactPublicationCheckpoint.OperationApplied);
        }

        return journal;
    }

    static void RestoreDisplaced(string displaced, string path)
    {
        try
        {
            File.Move(displaced, path, false);
        }
        catch (IOException)
        {
            // Someone re-created the path meanwhile: never overwrite it, keep the displaced bytes beside it.
            File.Move(displaced, $"{path}.cratis-displaced-{Guid.NewGuid():N}", false);
        }
    }

    /// <summary>
    /// Rolls back what this publication applied and refuses, because a file changed after analysis. Nothing the user changed is replaced or removed.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="path">The relative path that changed.</param>
    /// <exception cref="UnsafeArtifactPublication">Always.</exception>
    static void Changed(string destination, string path)
    {
        ArtifactPublicationRecovery.Recover(destination, CancellationToken.None);
        throw new UnsafeArtifactPublication(
            $"File '{path}' changed while the render was publishing; nothing was replaced and your change is kept.",
            null,
            "Render again with --keep-scaffold-edits.");
    }

    /// <summary>
    /// Makes every managed script executable. Unchanged files are not rewritten, so this repairs a wrapper an earlier CLI published without execute.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="prepared">The prepared publication whose manifest names the managed artifacts.</param>
    static void RepairExecutableScripts(string destination, PreparedArtifactPublication prepared)
    {
        foreach (var artifact in prepared.Manifest.Artifacts.Where(_ => ExecutableArtifacts.IsScript(_.Path)))
        {
            var path = ArtifactPublicationStorage.ArtifactPath(destination, artifact.Path);
            if (File.Exists(path))
            {
                ExecutableArtifacts.Apply(path, artifact.Path);
            }
        }
    }

    static void WriteJournal(string destination, ArtifactPublicationJournal journal) =>
        ArtifactPublicationStorage.WriteControlFile(
            destination,
            ArtifactPublicationStorage.JournalPath(destination),
            ArtifactPublicationStorage.Serialize(journal));

    static void RemoveEmptyNewDestination(string destination, bool destinationExisted)
    {
        if (!destinationExisted && Directory.Exists(destination) && !Directory.EnumerateFileSystemEntries(destination).Any())
        {
            Directory.Delete(destination);
        }
    }
}
