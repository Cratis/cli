// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Context;

/// <summary>
/// Sets a value in the current context.
/// </summary>
[LlmDescription("Sets a configuration key in the current context (e.g. 'server', 'client-id', 'client-secret'). Example: cratis context set-value server chronicle://host:35000")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("set-value", "Set a value in the current context", Branch = typeof(ContextBranch))]
[CliExample("context", "set-value", "server", "chronicle://myhost:35000")]
[CliExample("context", "set-value", "client-id", "my-app")]
[LlmOption("<KEY>", "string", "Key to set: server, event-store, namespace, client-id, client-secret (positional). These update the active context's defaults.")]
[LlmOption("<VALUE>", "string", "Value to assign (positional)")]
public class SetValueCommand : AsyncCommand<SetValueSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, SetValueSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        return CliConfiguration.Update(
        (config, save) =>
        {
            var ctx = config.GetCurrentContext();

            switch (settings.Key.ToLowerInvariant().Replace(' ', '-').Replace('_', '-'))
            {
                case "server":
                    ctx.Server = settings.Value;
                    break;
                case "event-store":
                    ctx.EventStore = settings.Value;
                    break;
                case "namespace":
                    ctx.Namespace = settings.Value;
                    break;
                case "client-id":
                    ctx.ClientId = settings.Value;
                    break;
                case "client-secret":
                    ctx.ClientSecret = settings.Value;
                    break;
                default:
                    OutputFormatter.WriteError(format, $"Unknown context key: '{settings.Key}'", "Valid keys: server, event-store, namespace, client-id, client-secret", ExitCodes.NotFoundCode);
                    return ExitCodes.NotFound;
            }

            save();
            var displayValue = settings.Key.ToLowerInvariant().Replace(' ', '-').Replace('_', '-') == "client-secret" ? "********" : settings.Value;
            OutputFormatter.WriteMessage(format, $"Set '{settings.Key}' to '{displayValue}' in context '{config.ActiveContextName}'");
            return ExitCodes.Success;
        },
        cancellationToken);
    }
}
