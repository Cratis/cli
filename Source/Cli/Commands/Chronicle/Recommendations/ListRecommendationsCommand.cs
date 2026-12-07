// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Chronicle.Recommendations;

/// <summary>
/// Lists recommendations for an event store.
/// </summary>
[LlmDescription("Lists active recommendations from the Chronicle server. Recommendations are automated suggestions for maintenance tasks such as rerunning projections or handling schema migrations.")]
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("list", "List recommendations", Branch = typeof(ChronicleBranch.Recommendations))]
[CliExample("chronicle", "recommendations", "list")]
[LlmOutputAdvice("plain", "When empty, JSON is smaller (2B vs 34B). With data, use plain for consistency.")]
public class ListRecommendationsCommand : ChronicleCommand<EventStoreSettings>
{
    /// <inheritdoc/>
    protected override async Task<int> ExecuteCommandAsync(IServices services, EventStoreSettings settings, string format)
    {
        var recommendations = await services.Recommendations.GetRecommendations(new GetRecommendationsRequest
        {
            EventStore = settings.ResolveEventStore(),
            Namespace = settings.ResolveNamespace()
        });

        if (!recommendations.IsSuccess)
        {
            const string failure = "Server error: Could not list recommendations.";
            var message = recommendations.CorrelationId == Guid.Empty
                ? failure
                : $"{failure} Correlation ID: {recommendations.CorrelationId}.";
            OutputFormatter.WriteError(format, message, null, ExitCodes.ServerErrorCode);
            return ExitCodes.ServerError;
        }

        var list = (recommendations.Data ?? []).ToList();

        OutputFormatter.Write(
            format,
            list,
            ["Id", "Name", "Type", "Description", "Occurred"],
            rec =>
            [
                rec.Id.ToString(),
                rec.Name,
                rec.Type,
                rec.Description,
                rec.Occurred?.ToString() ?? string.Empty
            ]);

        return ExitCodes.Success;
    }
}
