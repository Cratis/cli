// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Build;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Establishes independent trust pins before credential use.</summary>
/// <param name="http">http for the bound Studio connection.</param>
internal sealed class StudioOAuthAddress(HttpClient http)
{
    const string HostedResource = "https://mcp.cratis.studio/mcp";
    const string HostedIssuer = "https://identity.cratis.studio/";

    internal static Uri Https(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri is not { Scheme: "https", UserInfo.Length: 0, Fragment.Length: 0, Query.Length: 0 })
            throw new StudioMcpError("Studio OAuth requires an HTTPS address without user information, query or fragment.");
        return uri;
    }

    internal static bool SameOrigin(Uri left, Uri right) => left.GetLeftPart(UriPartial.Authority) == right.GetLeftPart(UriPartial.Authority);

    internal async Task<StudioMcpBinding> Resolve(StudioConfiguration studio, string? resourcePin, string? issuerPin, CancellationToken cancellationToken)
    {
        var site = Https(studio.Url);
        var hosted = site == new Uri(StudioAddress.Hosted);
        var resource = resourcePin is null ? await AdvertisedResource(http, site, hosted, cancellationToken) : Resource(resourcePin);
        var hostedPair = hosted && resource.AbsoluteUri == HostedResource;
        if (resourcePin is null) CheckAdvertisedOrigin(site, resource, hostedPair);
        var issuer = issuerPin ?? DefaultIssuer(hostedPair);
        _ = Https(issuer);
        return new(site.AbsoluteUri, studio.Organization, resource.AbsoluteUri, issuer, StudioMcpBinding.PublicClient);
    }

    static string DefaultIssuer(bool hostedPair) => hostedPair ? HostedIssuer : throw new StudioMcpError("Specify the trusted Identity issuer with --mcp-issuer.");

    static void CheckAdvertisedOrigin(Uri site, Uri resource, bool hostedPair)
    {
        if (!hostedPair && !SameOrigin(site, resource)) throw new StudioMcpError("Specify the independent cross-origin Studio tool address with --mcp-url.");
    }

    static Uri Resource(string value)
    {
        var uri = Https(value);
        if (uri.AbsolutePath.TrimEnd('/') is not ("" or "/mcp")) throw StudioOAuthHttp.Invalid();
        return new Uri(uri, "/mcp");
    }

    static async Task<Uri> AdvertisedResource(HttpClient http, Uri site, bool hosted, CancellationToken cancellationToken)
    {
        var descriptor = await StudioOAuthHttp.Get(http, new Uri(site, "/api/builders/session"), cancellationToken);
        var tools = (descriptor["tools"] as JsonArray)?.OfType<JsonObject>().Where(tool => tool["name"]?.ToString() == BuildSessionTools.Studio).ToArray();
        if (tools is { Length: 0 } && hosted) return new(HostedResource);
        if (tools is not { Length: 1 } || tools[0]["url"]?.ToString() is not { } url)
            throw new StudioMcpError("No unique Studio MCP address was advertised. Specify --mcp-url.");
        return Resource(url);
    }
}
