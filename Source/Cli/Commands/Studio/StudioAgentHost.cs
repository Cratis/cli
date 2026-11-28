// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Build;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Owns the agent's upstream access and grants writes only during an authorized prompt.</summary>
/// <param name="agent">The hosted agent.</param>
/// <param name="pipe">The host-owned endpoint.</param>
/// <param name="admission">The prompt's admission gate.</param>
/// <param name="session">The trusted parent session.</param>
internal sealed class StudioAgentHost(IBuildAgent agent, StudioAgentPipe pipe, StudioAgentAdmission admission, BuildAgentSession session) : IBuildAgent
{
    public string Name => agent.Name;

    HttpClient? Client { get; init; }
    BuildAgentSession? Inner { get; init; }

    public async Task<BuildAgentReply> Prompt(string prompt, IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken)
    {
        Inner?.MayChangeTools = session.MayChangeTools;
        admission.Begin(session.MayChangeTools);
        await using var revoke = cancellationToken.Register(() => admission.Begin(false));
        try
        {
            return await agent.Prompt(prompt, environment, cancellationToken);
        }
        finally
        {
            admission.Begin(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        admission.Begin(false);
        await pipe.DisposeAsync();
        Client?.Dispose();
        await agent.DisposeAsync();
    }

    internal static IBuildAgent Start(StudioMcpBinding? binding, BuildAgentSession session, Func<BuildAgentSession, IBuildAgent> create)
    {
        if (binding is null) return create(session);
        var http = new HttpClient(StudioOAuthHttp.Transport());
        if (session.StudioSession is { } id) http.DefaultRequestHeaders.Add(ModelingSession.SessionHeader, id.ToString("D"));
        var client = new StudioMcpClient(http, new Uri(binding.Resource), StudioMcpTokens.Open(binding, StudioMcpGrants.Open()).Access);
        var admission = new StudioAgentAdmission();
        var pipe = new StudioAgentPipe(new StudioAgentRpc(client, admission).Dispatch);
        try
        {
            var tools = session.Tools.Select(tool => tool.Name == BuildSessionTools.Studio ? tool with { Arguments = [.. tool.Arguments, "--pipe", pipe.Name["cratis-studio-".Length..]] } : tool);
            var inner = session with { Tools = [.. tools] };
            return new StudioAgentHost(create(inner), pipe, admission, session) { Client = http, Inner = inner };
        }
        catch
        {
            pipe.DisposeAsync().AsTask().GetAwaiter().GetResult();
            http.Dispose();
            throw;
        }
    }
}
