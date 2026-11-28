// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Discovers OAuth endpoints, checking the resource and issuer independently.</summary>
/// <param name="http">http for the bound Studio connection.</param>
internal sealed partial class StudioOAuthDiscovery(HttpClient http)
{
    [GeneratedRegex("\\G\\s*(?<name>[A-Za-z0-9_-]+)\\s*=\\s*(?:\"(?<value>[^\"\\\\]*)\"|([A-Za-z0-9._~-]+))\\s*(?:,|$)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 200)]
    private static partial Regex ChallengeParameter { get; }

    internal async Task<(Uri Authorize, Uri Token)> Discover(StudioMcpBinding binding, CancellationToken cancellationToken)
    {
        var resource = StudioOAuthAddress.Https(binding.Resource);
        using var probe = await http.GetAsync(resource, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (probe.StatusCode != HttpStatusCode.Unauthorized) throw StudioOAuthHttp.Invalid();
        var metadata = await StudioOAuthHttp.Get(http, Challenge(probe, resource), cancellationToken);
        if (metadata["resource"]?.ToString() != binding.Resource) throw StudioOAuthHttp.Invalid();
        Require(metadata, "authorization_servers", binding.Issuer);
        Require(metadata, "scopes_supported", "studio:mcp:read");
        Require(metadata, "scopes_supported", "studio:mcp:write");
        return await Endpoints(binding.Issuer, cancellationToken);
    }

    static void Require(JsonObject metadata, string key, string value)
    {
        if (metadata[key] is not JsonArray values || !values.Any(item => item?.ToString() == value)) throw StudioOAuthHttp.Invalid();
    }

    static Uri Endpoint(string? value, Uri pin)
    {
        var uri = StudioOAuthAddress.Https(value);
        return StudioOAuthAddress.SameOrigin(uri, pin) ? uri : throw StudioOAuthHttp.Invalid();
    }

    static Uri Challenge(HttpResponseMessage response, Uri resource)
    {
        var challenges = response.Headers.WwwAuthenticate.Where(item => item.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (challenges.Length != 1) throw StudioOAuthHttp.Invalid();
        var parameters = challenges[0].Parameter ?? string.Empty;
        var offset = 0;
        string? location = null;
        foreach (Match field in ChallengeParameter.Matches(parameters))
        {
            offset += field.Length;
            if (!field.Groups["name"].Value.Equals("resource_metadata", StringComparison.OrdinalIgnoreCase)) continue;
            if (location is not null) throw StudioOAuthHttp.Invalid();
            location = field.Groups["value"].Value;
        }
        if (offset != parameters.Length) throw StudioOAuthHttp.Invalid();
        return Endpoint(location, resource);
    }

    async Task<(Uri, Uri)> Endpoints(string expected, CancellationToken cancellationToken)
    {
        var issuer = StudioOAuthAddress.Https(expected);
        var metadata = await StudioOAuthHttp.Get(http, new Uri(issuer, "/.well-known/oauth-authorization-server" + issuer.AbsolutePath.TrimEnd('/')), cancellationToken);
        if (metadata["issuer"]?.ToString() != expected) throw StudioOAuthHttp.Invalid();
        Require(metadata, "response_types_supported", "code");
        Require(metadata, "code_challenge_methods_supported", "S256");
        return (Endpoint(metadata["authorization_endpoint"]?.ToString(), issuer), Endpoint(metadata["token_endpoint"]?.ToString(), issuer));
    }
}
