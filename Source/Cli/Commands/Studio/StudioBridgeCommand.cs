// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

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
        var input = new DirectMcpBoundedReader(Console.In, 1024 * 1024);
        using var replies = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
        await using var requests = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        while (await input.ReadLine(cancellationToken) is { } line)
        {
            if (JsonNode.Parse(line) is not JsonObject rpc) return ExitCodes.ValidationError;
            await requests.WriteLineAsync(line.AsMemory(), cancellationToken);
            if (rpc["id"] is null) continue;
            var reply = await replies.ReadLineAsync(cancellationToken);
            if (reply is null) return ExitCodes.AuthenticationError;
            await Console.Out.WriteLineAsync(reply.AsMemory(), cancellationToken);
        }
        return ExitCodes.Success;
    }
}
