// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Validates requests to change the migration part of a saved AI selection.</summary>
static class AiMigrationSelection
{
    internal static int Synchronize(string project, string corpusPath, AiConfiguration configuration, AiMigrationSettings settings)
    {
        var changes = AiCorpusSynchronizer.Synchronize(project, corpusPath, configuration, new(settings.Force, new(settings.DryRun), WriteOnlyProfiles: true));
        return AiInstallCommand.Write(changes, settings.ResolveOutputFormat(), settings.DryRun, configuration.Profiles);
    }

    internal static int? InvalidId(AiMigrationSettings settings) => settings.Ids.FirstOrDefault(id => !AiMigrationProfiles.IsMigration(id)) is { } id
        ? Invalid(settings, $"'{id}' is not a migration profile ID. Migration IDs start with 'cratis/migrate/'.")
        : null;

    internal static int Invalid(AiMigrationSettings settings, string problem)
    {
        OutputFormatter.WriteError(settings.ResolveOutputFormat(), problem, "Run 'cratis ai migrations list' to see available migration profiles.", ExitCodes.ValidationErrorCode);
        return ExitCodes.ValidationError;
    }
}
