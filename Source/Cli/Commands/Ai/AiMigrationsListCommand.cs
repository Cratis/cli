// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Lists the migration guidance offered by the corpus and marks what applies to the project.</summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("list", "List the corpus's migration profiles. A profile is relevant when the project declares a matching package at the starting major.", Branch = typeof(AiBranch.Migrations))]
[LlmDescription("Read-only. Reads declared NuGet and npm versions without restoring packages or installing guidance. Use --output json to read each profile's relevant flag.")]
[CliExample("ai", "migrations", "list", "--output", "json")]
public sealed class AiMigrationsListCommand : AsyncCommand<AiMigrationsListSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, AiMigrationsListSettings settings, CancellationToken cancellationToken)
    {
        using var corpus = AiCorpusSource.Resolve(settings.Source ?? Environment.GetEnvironmentVariable("CRATIS_AI_SOURCE"));
        var migrations = AiMigrationProfiles.Find(corpus.Path, Directory.GetCurrentDirectory());
        OutputFormatter.Write(
            settings.ResolveOutputFormat(),
            migrations,
            ["Profile", "Product", "From", "To", "Relevant"],
            profile => [profile.Id, profile.Product ?? "-", Major(profile.From), Major(profile.To), profile.Relevant ? "yes" : "no"],
            profile => $"{profile.Id}\t{(profile.Relevant ? "relevant" : "not relevant")}");
        return Task.FromResult(ExitCodes.Success);
    }

    static string Major(int? version) => version?.ToString(CultureInfo.InvariantCulture) ?? "-";
}
