// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ReplayPartitionContract = Cratis.Chronicle.Contracts.Observation.ReplayPartition;

namespace Cratis.Cli.Commands.Chronicle.Observers;

/// <summary>
/// Replays a specific partition of an observer.
/// </summary>
[LlmDescription("Replays a single partition (event source) of an observer from the beginning. Use to have a reactor handle one partition's events again; its side effects can repeat. Do not use it to repair a read model; use 'replay' for a projection or reducer.")]
[CommandEffect(CommandEffect.Destructive)]
[CliCommand("replay-partition", "Replay a specific partition of an observer", Branch = typeof(ChronicleBranch.Observers), DynamicCompletion = "observers")]
[CliExample("chronicle", "observers", "replay-partition", "550e8400-e29b-41d4-a716-446655440000", "my-partition")]
[LlmOption("<OBSERVER_ID>", "string", "Observer identifier (from 'cratis chronicle observers list') (positional)")]
[LlmOption("<PARTITION>", "string", "Partition key (typically an event source ID) (positional)")]
public class ReplayPartitionCommand : ChronicleCommand<PartitionCommandSettings>
{
    /// <inheritdoc/>
    protected override string GetConfirmationPrompt(PartitionCommandSettings settings) =>
        $"Are you sure you want to replay partition '{settings.Partition}' of observer '{settings.ObserverId}'?";

    /// <inheritdoc/>
    protected override async Task<int> ExecuteCommandAsync(IServices services, PartitionCommandSettings settings, string format)
    {
        await services.Observers.ReplayPartition(new ReplayPartitionContract
        {
            EventStore = settings.ResolveEventStore(),
            Namespace = settings.ResolveNamespace(),
            ObserverId = settings.ObserverId,
            EventSequenceId = await settings.ResolveEventSequenceId(services.Observers),
            Partition = settings.Partition
        });

        OutputFormatter.WriteMessage(format, $"Replay started for partition '{settings.Partition}' of observer '{settings.ObserverId}'");
        return ExitCodes.Success;
    }
}
