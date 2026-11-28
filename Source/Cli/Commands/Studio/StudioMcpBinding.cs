// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Cli.Commands.Studio;

/// <summary>The independent pins and organization to which one Studio grant belongs.</summary>
internal sealed record StudioMcpBinding(string StudioUrl, string Organization, string Resource, string Issuer, string ClientId)
{
    internal const string PublicClient = "cratis-cli";
    internal const string RequestedScopes = "studio:mcp:read studio:mcp:write offline_access";

    internal string Key => "studio-oauth-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));
}
