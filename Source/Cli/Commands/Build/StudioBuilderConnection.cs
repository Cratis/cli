// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Studio;

namespace Cratis.Cli.Commands.Build;

/// <summary>Registers or reconnects a builder and publishes its verified Studio selection.</summary>
/// <param name="studio">The candidate connection.</param>
/// <param name="client">The builder client.</param>
/// <param name="credentials">The builder credential store.</param>
/// <param name="selection">The Studio selection to update.</param>
internal sealed class StudioBuilderConnection(StudioConfiguration studio, StudioBuilderClient client, StudioCredentials credentials, StudioSelection selection)
{
    internal async Task<StudioBuilderWelcome?> Connect(
        BuildConnectSettings settings,
        Func<CancellationToken, Task<(StudioMcpBinding Binding, StudioMcpGrants Grants, StudioMcpGrant? Grant)>> verifySignIn,
        CancellationToken cancellationToken)
    {
        var replacingRegistration = studio.BuilderId is not null || (settings.Force && selection.HasActiveBuilder);
        var withBuilderToken = await AuthenticateBuilder(settings, cancellationToken);
        if (!replacingRegistration || withBuilderToken is null)
        {
            // Keep a first registration available for retry if browser sign-in fails.
            await selection.Stage(cancellationToken, withBuilderToken);
            withBuilderToken = null;
        }

        var signIn = await verifySignIn(cancellationToken);
        if (withBuilderToken is not null && !settings.NoWait)
        {
            var welcome = await WaitForApproval(cancellationToken);
            await selection.Publish(signIn, cancellationToken, withBuilderToken);
            return welcome;
        }

        await selection.Publish(signIn, cancellationToken, withBuilderToken);
        return settings.NoWait ? null : await WaitForApproval(cancellationToken);
    }

    async Task<Func<Action, Task>?> AuthenticateBuilder(BuildConnectSettings settings, CancellationToken cancellationToken)
    {
        var token = settings.Force || studio.BuilderId is null ? null : await credentials.BuilderToken(studio, cancellationToken);
        if (studio.BuilderId is { } id && token is not null)
        {
            client.Authenticate(id, token);
            return null;
        }

        token = StudioCredentials.NewToken();
        var name = settings.Name ?? studio.BuilderName ?? Environment.MachineName;
        var registration = await client.Register(name, Environment.MachineName, token, cancellationToken);
        studio.BuilderId = registration.BuilderId;
        studio.BuilderName = name;
        studio.BuilderTokenSlot = Guid.NewGuid();
        client.Authenticate(registration.BuilderId, token);
        AnsiConsole.MarkupLineInterpolated($"Registered [bold]{name}[/] with {studio.Organization}. Ask a maintainer to approve it in Studio under Settings > Builders with the code [bold]{registration.Code}[/] before {registration.Expires.ToLocalTime():t}.");
        return save => credentials.PublishBuilderToken(studio, token, save, cancellationToken);
    }

    async Task<StudioBuilderWelcome> WaitForApproval(CancellationToken cancellationToken)
    {
        var loop = new BuildLoop(client, (order, _, _) => Task.FromResult(new JsonObject()), BuildHostFactory.Log);
        var welcome = await loop.Connect(BuilderManifests.For(null, "cratis build"), cancellationToken);
        await client.Disconnect(cancellationToken);
        return welcome;
    }
}
