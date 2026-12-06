// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Adds temporary migration guidance to the saved AI selection.</summary>
[CommandEffect(CommandEffect.Local)]
[CliCommand("add", "Add one or more migration profiles to the saved AI selection and resynchronize the corpus.", Branch = typeof(AiBranch.Migrations))]
[LlmDescription("Requires an existing .cratis/ai.json. Pass only offered cratis/migrate/* IDs. Existing harnesses, languages, and non-migration profiles are kept. Invalid requests return 5 (validation_error). Use --dry-run to preview.")]
[CliExample("ai", "migrations", "add", "cratis/migrate/arc-24-to-25")]
public sealed class AiMigrationsAddCommand : AsyncCommand<AiMigrationSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, AiMigrationSettings settings, CancellationToken cancellationToken)
    {
        if (settings.Ids.Length == 0) return Task.FromResult(AiMigrationSelection.Invalid(settings, "Specify at least one migration profile ID."));
        if (AiMigrationSelection.InvalidId(settings) is { } invalid) return Task.FromResult(invalid);

        var project = Directory.GetCurrentDirectory();
        var configuration = AiCorpusSynchronizer.ReadConfiguration(project);
        using var corpus = AiInstallCommand.Corpus(settings);
        var offered = AiMigrationProfiles.Offered(corpus.Path);
        if (settings.Ids.FirstOrDefault(id => !offered.Contains(id)) is { } unknown)
        {
            return Task.FromResult(AiMigrationSelection.Invalid(settings, $"Cratis AI does not offer migration profile '{unknown}'."));
        }
        var profiles = configuration.Profiles.Concat(settings.Ids.Except(configuration.Profiles, StringComparer.Ordinal));
        return Task.FromResult(AiMigrationSelection.Synchronize(project, corpus.Path, configuration with { Profiles = [.. profiles] }, settings));
    }
}
