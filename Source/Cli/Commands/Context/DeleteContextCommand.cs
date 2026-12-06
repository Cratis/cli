// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Context;

/// <summary>
/// Deletes a named context. Cannot delete the currently active context.
/// </summary>
[LlmDescription("Deletes a named context from the configuration. Destructive — prompts for confirmation unless --yes is specified.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("delete", "Delete a context", Branch = typeof(ContextBranch), DynamicCompletion = "contexts")]
[CliExample("context", "delete", "old-dev")]
[LlmOutputAdvice("plain", "Plain outputs a confirmation message.")]
[LlmOption("<NAME>", "string", "Name of the context to delete (positional)")]
public class DeleteContextCommand : AsyncCommand<ContextNameSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, ContextNameSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        if (Validate(CliConfiguration.Load(), settings.Name, format) is { } validation)
        {
            return Task.FromResult(validation);
        }

        if (ConfirmationHelper.ConfirmOrExit(settings, $"Are you sure you want to delete context '{settings.Name}'?", format) is { } confirmationExitCode)
        {
            return Task.FromResult(confirmationExitCode);
        }

        return CliConfiguration.Update(
        (config, save) =>
        {
            if (Validate(config, settings.Name, format) is { } invalid) return invalid;

            config.Contexts.Remove(settings.Name);
            save();

            OutputFormatter.WriteMessage(format, $"Deleted context '{settings.Name}'.");
            return ExitCodes.Success;
        },
        cancellationToken);
    }

    static int? Validate(CliConfiguration config, string name, string format)
    {
        if (!config.Contexts.ContainsKey(name))
        {
            OutputFormatter.WriteError(format, $"Context '{name}' does not exist", errorCode: ExitCodes.NotFoundCode);
            return ExitCodes.NotFound;
        }

        if (name == CliConfiguration.DefaultContextName)
        {
            OutputFormatter.WriteError(format, $"Cannot delete the default context '{name}'", "Rename it with: cratis context rename default <new-name>", ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }

        if (config.ActiveContextName == name)
        {
            OutputFormatter.WriteError(format, $"Cannot delete the active context '{name}'", "Switch to a different context first with: cratis context set <other>", ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }

        return null;
    }
}
