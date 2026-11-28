// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Publishes a Studio binding only after verifying the organization with the protected tool.</summary>
internal static class StudioSignIn
{
    internal static async Task Connect(BuildConnectSettings settings, StudioConfiguration studio, CliConfiguration configuration, CancellationToken cancellationToken)
    {
        var previous = StudioMcpBinding.From(studio);
        var binding = await new StudioOAuthAddress(StudioOAuthHttp.Client).Resolve(studio, settings.McpUrl ?? previous?.Resource, settings.McpIssuer ?? previous?.Issuer, cancellationToken);
        var grants = StudioMcpGrants.Open();
        if (previous == binding && await Resume(binding, grants, cancellationToken)) return;
        if (!GlobalSettings.IsInteractiveEnvironment()) throw new StudioMcpError("Run `cratis build connect` interactively as the same OS user to sign in to Studio.");
        var endpoints = await new StudioOAuthDiscovery(StudioOAuthHttp.Client).Discover(binding, cancellationToken);
        var tokens = await Authorize(binding, endpoints, cancellationToken);
        await Verify(binding, (rejected, _) => rejected is null ? Task.FromResult(tokens.Access) : throw new StudioSignInRequired(), cancellationToken);
        await using var lease = await StudioMcpTokens.SharedLock().Acquire(binding.Key, cancellationToken);
        var old = await grants.Read(binding, cancellationToken);
        await grants.Save(tokens.Grant, cancellationToken);
        try
        {
            studio.McpUrl = binding.Resource;
            studio.McpIssuer = binding.Issuer;
            configuration.Save();
        }
        catch
        {
            if (old is null) await grants.Delete(binding, CancellationToken.None);
            else await grants.Save(old, CancellationToken.None);
            throw;
        }
    }

    static async Task<bool> Resume(StudioMcpBinding binding, StudioMcpGrants grants, CancellationToken cancellationToken)
    {
        try
        {
            await Verify(binding, StudioMcpTokens.Open(binding, grants).Access, cancellationToken);
            return true;
        }
        catch (StudioSignInRequired)
        {
            return false;
        }
    }

    static async Task Verify(StudioMcpBinding binding, Func<string?, CancellationToken, Task<string>> access, CancellationToken cancellationToken)
    {
        var client = new StudioMcpClient(StudioOAuthHttp.Client, new Uri(binding.Resource), access);
        var who = await client.Call("studio_whoami", [], cancellationToken);
        if (who?["organization"]?.ToString() != binding.Organization) throw new StudioMcpError("Studio sign-in did not confirm the selected organization.");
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
            return await StudioOAuthTokens.Exchange(endpoints.Token, binding, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = redirect.AbsoluteUri, ["code_verifier"] = proof.Verifier }, deadline.Token);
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
