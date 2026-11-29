// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Llm;

/// <summary>
/// Removes the language model configuration.
/// </summary>
[LlmDescription("Removes the language model configuration, including the stored API key. Destructive — prompts for confirmation unless --yes is specified.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("clear", "Remove the configured language model", Branch = typeof(LlmBranch))]
[CliExample("llm", "clear")]
[CliExample("llm", "clear", "--yes")]
[LlmOutputAdvice("plain", "Plain outputs a confirmation message.")]
public class ClearLlmCommand : AsyncCommand<GlobalSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, GlobalSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        if (CliConfiguration.Load().Llm is null)
        {
            OutputFormatter.WriteMessage(format, "No language model configured.");
            return Task.FromResult(ExitCodes.Success);
        }

        if (ConfirmationHelper.ConfirmOrExit(settings, "Are you sure you want to remove the language model configuration?", format) is { } confirmationExitCode)
        {
            return Task.FromResult(confirmationExitCode);
        }

        return CliConfiguration.Update(
        (config, save) =>
        {
            config.Llm = null;
            save();

            OutputFormatter.WriteMessage(format, "Removed the language model configuration.");
            return ExitCodes.Success;
        },
        cancellationToken);
    }
}
