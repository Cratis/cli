// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Publishes a Studio binding only after verifying the organization with the protected tool.</summary>
internal static class StudioSignIn
{
    internal static async Task Connect(BuildConnectSettings settings, StudioConfiguration studio, StudioSelection selection, CancellationToken cancellationToken)
    {
        var previous = StudioMcpBinding.From(studio);
        var binding = await new StudioOAuthAddress(StudioOAuthHttp.Client).Resolve(studio, settings.McpUrl ?? previous?.Resource, settings.McpIssuer ?? previous?.Issuer, cancellationToken);
        var grants = StudioMcpGrants.Open();
        if (previous == binding && await Resume(binding, grants, cancellationToken))
        {
            await selection.Publish(binding, grants, null, cancellationToken);
            return;
        }
        if (!GlobalSettings.IsInteractiveEnvironment()) throw new StudioMcpError("Run `cratis build connect` interactively as the same OS user to sign in to Studio.");
        var endpoints = await new StudioOAuthDiscovery(StudioOAuthHttp.Client).Discover(binding, cancellationToken);
        var tokens = await Authorize(binding, endpoints, cancellationToken);
        await VerifyThenPublish(Client(binding, (rejected, _) => rejected is null ? Task.FromResult(tokens.Access) : throw new StudioSignInRequired()), binding, () => selection.Publish(binding, grants, tokens.Grant, cancellationToken), cancellationToken);
    }

    internal static async Task VerifyThenPublish(StudioMcpClient client, StudioMcpBinding binding, Func<Task> publish, CancellationToken cancellationToken)
    {
        await Verify(client, binding, cancellationToken);
        await publish();
    }

    static async Task<bool> Resume(StudioMcpBinding binding, StudioMcpGrants grants, CancellationToken cancellationToken)
    {
        try
        {
            await Verify(Client(binding, StudioMcpTokens.Open(binding, grants).Access), binding, cancellationToken);
            return true;
        }
        catch (StudioSignInRequired)
        {
            return false;
        }
    }

    static StudioMcpClient Client(StudioMcpBinding binding, Func<string?, CancellationToken, Task<string>> access) =>
        new(StudioOAuthHttp.Client, new Uri(binding.Resource), access) { ResponseLimit = 65536, Deadline = TimeSpan.FromSeconds(15) };

    static async Task Verify(StudioMcpClient client, StudioMcpBinding binding, CancellationToken cancellationToken)
    {
        var who = await client.Call("studio_whoami", [], cancellationToken);
        if (Organization(who) != binding.Organization) throw new StudioMcpError("Studio sign-in did not confirm the selected organization.");
    }

    static string? Organization(JsonNode? who)
    {
        if (who is not JsonObject org || org["organization"] is not JsonValue value) return null;
        return value.TryGetValue<string>(out var name) ? name : null;
    }

    static async Task<StudioOAuthTokens> Authorize(StudioMcpBinding binding, (Uri Authorize, Uri Token) endpoints, CancellationToken cancellationToken)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var redirect = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/callback");
        var proof = DirectChallenge.Create();
        using var query = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = binding.ClientId, ["response_type"] = "code", ["scope"] = StudioMcpBinding.RequestedScopes,
            ["resource"] = binding.Resource, ["state"] = proof.State, ["code_challenge_method"] = "S256",
            ["code_challenge"] = proof.Challenge, ["redirect_uri"] = redirect.AbsoluteUri
        });
        var browser = new DirectBrowser();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        try
        {
            await browser.Open(new UriBuilder(endpoints.Authorize) { Query = await query.ReadAsStringAsync(deadline.Token) }.Uri.AbsoluteUri, deadline.Token);
            var code = await browser.WaitForCallback(listener, redirect, proof.State, new Uri(binding.Issuer), deadline.Token);
            return await new StudioTokenEndpoint(StudioOAuthHttp.Client, endpoints.Token, binding).Redeem(code, redirect, proof.Verifier, deadline.Token);
        }
        catch (DirectAuthorizationDeclined)
        {
            throw new StudioMcpError("Studio sign-in or consent was declined. Run `cratis build connect` to try again.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new StudioMcpError("Timed out waiting for Studio sign-in.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            throw new StudioMcpError("Could not complete Studio browser sign-in.");
        }
    }
}
