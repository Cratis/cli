// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Studio;

/// <summary>The renewable part of a grant; an access token belongs only to the consuming process.</summary>
internal sealed record StudioMcpGrant(int Version, StudioMcpBinding Binding, string Scopes, string RefreshToken)
{
    public override string ToString() => nameof(StudioMcpGrant);
}
