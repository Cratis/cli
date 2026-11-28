// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Pipes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Options fixed when the parent creates an agent session.</summary>
public sealed class StudioBridgeSettings : CommandSettings
{
    /// <summary>Gets or sets the local host endpoint, not a credential-store selector.</summary>
    [CommandOption("--pipe <ID>")]
    public string? Pipe { get; set; }
}

/// <summary>Forwards Studio MCP without handing agents a bearer credential.</summary>
[CommandEffect(CommandEffect.Mutating)]
[CliCommand("_bridge", "Forward Studio MCP for a builder session", Branch = typeof(StudioBranch), IsHidden = true, ExcludeFromLlm = true)]
public sealed class StudioBridgeCommand : AsyncCommand<StudioBridgeSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, StudioBridgeSettings settings, CancellationToken cancellationToken)
    {
        if (!Guid.TryParseExact(settings.Pipe, "N", out var id)) return ExitCodes.AuthenticationError;
        await using var pipe = new NamedPipeClientStream(".", StudioAgentPipe.Address(id), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(5000, cancellationToken);
        await Pump(pipe, cancellationToken);
        return ExitCodes.Success;
    }

    static async Task Pump(Stream pipe, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var upstream = Console.OpenStandardInput().CopyToAsync(pipe, lifetime.Token);
        var downstream = pipe.CopyToAsync(Console.OpenStandardOutput(), lifetime.Token);
        await Task.WhenAny(upstream, downstream);
        await lifetime.CancelAsync();
        try
        {
            await Task.WhenAll(upstream, downstream);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
    }
}
