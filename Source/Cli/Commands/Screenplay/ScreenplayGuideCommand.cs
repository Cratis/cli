// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Prints the compact Screenplay authoring card.
/// </summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("guide", "Print a compact Screenplay authoring card: method, a complete example, the validate/specs/run loop and common traps", Branch = typeof(ScreenplayBranch))]
[CliExample("screenplay", "guide")]
[LlmDescription("Print the Screenplay authoring card, version-matched to the bundled Screenplay: method, one complete validated example, the validate, specs and run loop, common traps with diagnostic codes and the limits of the Stage target. Start here to model an application. Exit 0.")]
public sealed class ScreenplayGuideCommand : Command<GlobalSettings>
{
    /// <inheritdoc/>
    public override int Execute(CommandContext context, GlobalSettings settings, CancellationToken cancellationToken)
    {
        var guide = ScreenplayGuide.Read();
        var version = ScreenplayGuide.ScreenplayVersion;
        var format = settings.ResolveOutputFormat();
        if (string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) || string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal))
        {
            OutputFormatter.WriteObject(format, new { screenplayVersion = version, characters = guide.Length, guide });
            return ExitCodes.Success;
        }

        Console.Out.Write($"Screenplay {version}\n\n{guide}");
        return ExitCodes.Success;
    }
}
