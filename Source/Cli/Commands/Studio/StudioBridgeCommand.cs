// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Options fixed when the parent creates an agent session.</summary>
public sealed class StudioBridgeSettings : CommandSettings
{
    /// <summary>Gets or sets the nonsecret binding selector.</summary>
    [CommandOption("--binding <KEY>")]
    public string? Binding { get; set; }

    /// <summary>Gets or sets the modeling session identifier.</summary>
    [CommandOption("--session <ID>")]
    public Guid? Session { get; set; }
}

/// <summary>Forwards Studio MCP without handing agents a bearer credential.</summary>
[CommandEffect(CommandEffect.Mutating)]
[CliCommand("_bridge", "Forward Studio MCP for a builder session", Branch = typeof(StudioBranch), IsHidden = true, ExcludeFromLlm = true)]
public sealed class StudioBridgeCommand : AsyncCommand<StudioBridgeSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, StudioBridgeSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            var binding = StudioMcpBinding.From(CliConfiguration.Load().Studio);
            if (binding is null || binding.Key != settings.Binding) throw new StudioSignInRequired();
            var provider = StudioMcpTokens.Open(binding, StudioMcpGrants.Open());
            using var http = new HttpClient(StudioOAuthHttp.Transport()) { Timeout = Timeout.InfiniteTimeSpan };
            if (settings.Session is { } session) http.DefaultRequestHeaders.Add(ModelingSession.SessionHeader, session.ToString("D"));
            using var bridge = new DirectMcpBridge(http, new Uri(binding.Resource), Access, TextWriter.Null, new StudioSignInRequired().Message);
            await bridge.Run(Console.In, Console.Out, cancellationToken);
            return ExitCodes.Success;

            async Task<string> Access(string? rejected, CancellationToken token)
            {
                try
                {
                    return await provider.Access(rejected, token);
                }
                catch (StudioSignInRequired refused)
                {
                    throw new DirectAuthError(refused.Message);
                }
            }
        }
        catch (Exception ex) when (ex is StudioSignInRequired or StudioMcpError or DirectAuthError)
        {
            await Console.Error.WriteLineAsync("Studio tools unavailable. Run `cratis build connect` to sign in again.");
            return ExitCodes.AuthenticationError;
        }
    }
}
