// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Cli.Commands.Studio;

/// <summary>The independent pins and organization to which one Studio grant belongs.</summary>
/// <param name="StudioUrl">StudioUrl for the bound Studio connection.</param>
/// <param name="Organization">Organization for the bound Studio connection.</param>
/// <param name="Resource">Resource for the bound Studio connection.</param>
/// <param name="Issuer">Issuer for the bound Studio connection.</param>
/// <param name="ClientId">ClientId for the bound Studio connection.</param>
internal sealed record StudioMcpBinding(string StudioUrl, string Organization, string Resource, string Issuer, string ClientId)
{
    internal const string PublicClient = "cratis-cli";
    internal const string RequestedScopes = "studio:mcp:read studio:mcp:write offline_access";

    internal string Key => "studio-oauth-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));

    internal static StudioMcpBinding? From(StudioConfiguration? studio) => studio is { McpUrl: { } resource, McpIssuer: { } issuer }
        ? new(StudioOAuthAddress.Https(studio.Url).AbsoluteUri, studio.Organization, StudioOAuthAddress.Https(resource).AbsoluteUri, StudioOAuthAddress.Https(issuer).OriginalString, PublicClient)
        : null;
}
