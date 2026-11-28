// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Credential-isolated transport for Studio metadata and OAuth exchanges.</summary>
internal static class StudioOAuthHttp
{
    internal static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        CheckCertificateRevocationList = true,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 65536 };

    internal static async Task<JsonObject> Get(HttpClient http, Uri address, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(address, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new StudioMcpError($"Studio discovery returned HTTP {(int)response.StatusCode}.");
        return await Object(response, cancellationToken);
    }

    internal static async Task<JsonObject> Object(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return JsonNode.Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken)) as JsonObject ?? throw Invalid();
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    internal static StudioMcpError Invalid() => new("Invalid Studio OAuth metadata or token response.");
}
