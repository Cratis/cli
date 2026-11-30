// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Direct;

/// <summary>The token and revocation origins recorded with a grant at login.</summary>
/// <param name="Token">Token endpoint origin.</param>
/// <param name="Revocation">Revocation endpoint origin.</param>
internal sealed record DirectEndpointOrigins(string Token, string Revocation)
{
    internal static DirectEndpointOrigins From(DirectEndpoints endpoints) => new(Of(endpoints.Token), Of(endpoints.Revocation));

    internal static string Of(Uri uri) => string.Create(CultureInfo.InvariantCulture, $"{uri.Scheme}://{uri.IdnHost.ToLowerInvariant()}:{uri.Port}");
}

/// <summary>Scopes secret-bearing Direct operations to approved and previously bound origins.</summary>
/// <param name="issuerEndpoints">Additional endpoint origins approved per issuer in the user's CLI configuration.</param>
internal sealed class DirectEndpointPolicy(IDictionary<string, string[]>? issuerEndpoints)
{
    internal void Validate(DirectEndpoints endpoints, DirectEndpointOrigins? binding = null)
    {
        var origins = DirectEndpointOrigins.From(endpoints);
        if (binding is not null && origins != binding)
        {
            throw new DirectAuthError("The Direct token or revocation endpoint origin has changed. Run 'cratis direct login' again for this origin and tenant.");
        }

        if (!IsApproved(endpoints.Issuer, origins.Token) || !IsApproved(endpoints.Issuer, origins.Revocation))
        {
            throw new DirectAuthError("Direct token and revocation endpoints must use the issuer's origin or an origin approved for that issuer in ~/.cratis/config.json.");
        }
    }

    static bool MatchesOrigin(Uri issuer, string origin, string candidate) =>
        Uri.TryCreate(candidate, UriKind.Absolute, out var uri) &&
        DirectIssuerScheme.IsAllowedEndpoint(issuer, uri) &&
        IsOriginOnly(uri) &&
        origin == DirectEndpointOrigins.Of(uri);

    static bool IsOriginOnly(Uri uri) =>
        uri.AbsolutePath == "/" && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;

    bool IsApproved(Uri issuer, string origin) =>
        origin == DirectEndpointOrigins.Of(issuer) ||
        (issuerEndpoints?.TryGetValue(issuer.OriginalString, out var approved) == true &&
         approved?.Any(candidate => MatchesOrigin(issuer, origin, candidate)) == true);
}
