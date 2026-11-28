// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Token endpoint response. Only the renewable grant may enter the vault.</summary>
internal sealed record StudioOAuthTokens(string Access, DateTimeOffset Expires, StudioMcpGrant Grant)
{
    public override string ToString() => nameof(StudioOAuthTokens);

    internal static async Task<StudioOAuthTokens> Exchange(Uri endpoint, StudioMcpBinding binding, Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        fields.Add("client_id", binding.ClientId);
        fields.Add("resource", binding.Resource);
        using var form = new FormUrlEncodedContent(fields);
        using var response = await StudioOAuthHttp.Client.PostAsync(endpoint, form, cancellationToken);
        if (!response.IsSuccessStatusCode) await Refused(response, cancellationToken);
        var json = await StudioOAuthHttp.Object(response, cancellationToken);
        if (!string.Equals(json["token_type"]?.ToString(), "Bearer", StringComparison.OrdinalIgnoreCase)) throw StudioOAuthHttp.Invalid();
        if (!int.TryParse(json["expires_in"]?.ToString(), out var seconds) || seconds <= 0) throw StudioOAuthHttp.Invalid();
        var renewal = Value(json, "refresh_token", fields.GetValueOrDefault("refresh_token"));
        var scopes = Value(json, "scope", StudioMcpBinding.RequestedScopes);
        var grant = new StudioMcpGrant(1, binding, scopes, renewal);
        if (!StudioMcpGrants.IsValid(grant)) throw StudioOAuthHttp.Invalid();
        return new(Value(json, "access_token"), DateTimeOffset.UtcNow.AddSeconds(seconds), grant);
    }

    static string Value(JsonObject json, string name, string? fallback = null)
    {
        var value = json.ContainsKey(name) ? (json[name] as JsonValue)?.GetValue<string>() : fallback;
        return !string.IsNullOrWhiteSpace(value) ? value : throw StudioOAuthHttp.Invalid();
    }

    static async Task Refused(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
        {
            var error = await StudioOAuthHttp.Object(response, cancellationToken);
            if (error["error"]?.ToString() is "invalid_grant" or "access_denied") throw new StudioSignInRequired();
        }
        throw new StudioMcpError($"Studio token exchange returned HTTP {(int)response.StatusCode}. No Studio tool was called.");
    }
}

/// <summary>Terminal authentication failure, distinct from tool and network errors.</summary>
internal sealed class StudioSignInRequired() : Exception("Studio sign-in is no longer valid. Run `cratis build connect` to sign in again.");
