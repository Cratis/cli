// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Studio;

/// <summary>The discovered token endpoint for exactly one resource-bound grant.</summary>
/// <param name="http">The credential-isolated HTTP client.</param>
/// <param name="endpoint">The pinned issuer's token endpoint.</param>
/// <param name="binding">The validated Studio binding.</param>
internal sealed class StudioTokenEndpoint(HttpClient http, Uri endpoint, StudioMcpBinding binding)
{
    internal Task<StudioOAuthTokens> Redeem(string code, Uri redirect, string verifier, CancellationToken cancellationToken) =>
        Exchange(new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = redirect.AbsoluteUri, ["code_verifier"] = verifier }, cancellationToken);

    internal Task<StudioOAuthTokens> Refresh(StudioMcpGrant grant, CancellationToken cancellationToken) =>
        Exchange(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = grant.RefreshToken }, cancellationToken);

    async Task<StudioOAuthTokens> Exchange(Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        fields.Add("client_id", binding.ClientId);
        fields.Add("resource", binding.Resource);
        using var form = new FormUrlEncodedContent(fields);
        using var response = await http.PostAsync(endpoint, form, cancellationToken);
        return await StudioOAuthTokens.Read(response, binding, fields.GetValueOrDefault("refresh_token"), cancellationToken);
    }
}
