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

        var recovered = await Recover(destination, cancellationToken);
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
                prepared.Operations);
            ArtifactPublicationStorage.CreateControlDirectory(destination, ArtifactPublicationStorage.Serialize(journal));
            journalWritten = true;
            Stage(destination, prepared, cancellationToken);
            staged = true;
            cancellationToken.ThrowIfCancellationRequested();
            observer.OnCheckpoint(ArtifactPublicationCheckpoint.JournalWritten);

            Backup(destination, prepared.Operations, cancellationToken);
            journal = journal with { BackupsComplete = true };
            WriteJournal(destination, journal);
            observer.OnCheckpoint(ArtifactPublicationCheckpoint.BackupsCompleted);

            Apply(destination, prepared, journal, observer, cancellationToken);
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
        CancellationToken cancellationToken)
    {
        foreach (var operation in operations.Where(_ => _.HadPrevious))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArtifactPublicationStorage.WriteControlFile(
                destination,
                ArtifactPublicationStorage.BackupPath(destination, operation.Path),
                File.ReadAllBytes(ArtifactPublicationStorage.ArtifactPath(destination, operation.Path)));
            ArtifactPublicationRemovals.VerifyBackup(destination, operation);
        }
    }

    static void Apply(
        string destination,
        PreparedArtifactPublication prepared,
        ArtifactPublicationJournal journal,
        IArtifactPublicationObserver observer,
        CancellationToken cancellationToken)
    {
        foreach (var operation in prepared.Operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = ArtifactPublicationStorage.ArtifactPath(destination, operation.Path);
            if (operation.Kind == ArtifactOperationKind.Write)
            {
                if (prepared.Guarded.TryGetValue(operation.Path, out var analyzed))
                {
                    RevalidateScaffold(destination, operation, path, analyzed, journal);
                }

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
    /// Verifies, immediately before it is replaced, that a scaffold file still holds what analysis saw. When it changed,
    /// the change is preserved as the file's recoverable state, everything applied so far is rolled back and the publication is refused.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="operation">The scheduled write.</param>
    /// <param name="path">The full artifact path.</param>
    /// <param name="analyzed">The hash analysis saw, or null when the file did not exist.</param>
    /// <param name="journal">The current journal.</param>
    /// <exception cref="UnsafeArtifactPublication">The scaffold file changed since analysis.</exception>
    static void RevalidateScaffold(string destination, ArtifactOperation operation, string path, string? analyzed, ArtifactPublicationJournal journal)
    {
        var exists = File.Exists(path);
        var current = exists ? ArtifactPublicationStorage.Hash(path) : null;
        if (string.Equals(current, analyzed, StringComparison.Ordinal))
        {
            return;
        }

        if (exists)
        {
            // Make the edit the state rollback restores, so recovery cannot discard it.
            ArtifactPublicationStorage.WriteControlFile(destination, ArtifactPublicationStorage.BackupPath(destination, operation.Path), File.ReadAllBytes(path));
            if (!operation.HadPrevious)
            {
                WriteJournal(destination, journal with { Operations = [.. journal.Operations.Select(_ => _.Path == operation.Path ? _ with { HadPrevious = true } : _)] });
            }
        }

        ArtifactPublicationRecovery.Recover(destination, CancellationToken.None);
        throw new UnsafeArtifactPublication(
            $"Scaffold file '{operation.Path}' changed while the render was publishing; nothing was replaced and your change is kept.",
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
