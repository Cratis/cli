// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Context;

/// <summary>
/// Creates a new named context. If it is the first context, it becomes the current context automatically.
/// </summary>
[LlmDescription("Creates a new named context (server profile) with a connection string. Use to save connection settings for different Chronicle environments.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("create", "Create a new context", Branch = typeof(ContextBranch))]
[CliExample("context", "create", "dev", "--server", "chronicle://localhost:35000")]
[CliExample("context", "create", "prod", "--server", "chronicle://prod:35000", "-e", "production")]
[LlmOutputAdvice("plain", "Plain outputs a confirmation message.")]
[LlmOption("<NAME>", "string", "Name of the context to create (positional)")]
[LlmOption("--server", "string", "Chronicle server connection string for this context")]
[LlmOption("-e, --event-store", "string", "Default event store for this context")]
[LlmOption("-n, --namespace", "string", "Default namespace for this context")]
public class CreateContextCommand : AsyncCommand<CreateContextSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, CreateContextSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        return CliConfiguration.Update(
        (config, save) =>
        {
            if (string.IsNullOrWhiteSpace(settings.Name))
            {
                OutputFormatter.WriteError(format, "Context name cannot be empty or whitespace", errorCode: ExitCodes.ValidationErrorCode);
                return ExitCodes.ValidationError;
            }

            if (config.Contexts.ContainsKey(settings.Name))
            {
                OutputFormatter.WriteError(format, $"Context '{settings.Name}' already exists", $"Select it with 'cratis context set {settings.Name}' and update it with 'cratis context set-value', or 'cratis context delete' and recreate.", ExitCodes.ValidationErrorCode);
                return ExitCodes.ValidationError;
            }

            config.Contexts[settings.Name] = new CliContext
            {
                Server = settings.Server,
                EventStore = settings.EventStore,
                Namespace = settings.Namespace
            };

            // If this is the only context (or no current is set), auto-switch to it.
            if (config.Contexts.Count == 1 || string.IsNullOrWhiteSpace(config.ActiveContext))
            {
                config.ActiveContext = settings.Name;
            }

            save();

            var message = config.ActiveContext == settings.Name
                ? $"Created and switched to context '{settings.Name}'."
                : $"Created context '{settings.Name}'. Switch to it with: cratis context set {settings.Name}";

            OutputFormatter.WriteMessage(format, message);
            return ExitCodes.Success;
        },
        cancellationToken);
    }
}
