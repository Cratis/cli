// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Removes temporary migration guidance from the saved AI selection.</summary>
[CommandEffect(CommandEffect.Local)]
[CliCommand("remove", "Remove migration profiles from the saved AI selection and resynchronize the corpus. Pass IDs or --all.", Branch = typeof(AiBranch.Migrations))]
[LlmDescription("Requires an existing .cratis/ai.json. Pass cratis/migrate/* IDs or --all, not both. Other selections are kept. Invalid requests return 5 (validation_error). Use --dry-run to preview.")]
[CliExample("ai", "migrations", "remove", "--all")]
public sealed class AiMigrationsRemoveCommand : AsyncCommand<AiMigrationsRemoveSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, AiMigrationsRemoveSettings settings, CancellationToken cancellationToken)
    {
        if (settings.All == (settings.Ids.Length != 0))
        {
            return Task.FromResult(AiMigrationSelection.Invalid(settings, "Specify migration profile IDs or --all, but not both."));
        }
        if (AiMigrationSelection.InvalidId(settings) is { } invalid) return Task.FromResult(invalid);

        var project = Directory.GetCurrentDirectory();
        var configuration = AiCorpusSynchronizer.ReadConfiguration(project);
        using var corpus = AiInstallCommand.Corpus(settings);
        var profiles = settings.All
            ? configuration.Profiles.Where(id => !AiMigrationProfiles.IsMigration(id))
            : configuration.Profiles.Where(id => !settings.Ids.Contains(id, StringComparer.Ordinal));
        return Task.FromResult(AiMigrationSelection.Synchronize(project, corpus.Path, configuration with { Profiles = [.. profiles] }, settings));
    }
}
