// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Cli;

/// <summary>
/// Represents a named connection context that stores server, event store, namespace, credentials, and login session.
/// </summary>
public class CliContext
{
    /// <summary>
    /// Gets or sets the server connection string.
    /// </summary>
    public string? Server { get; set; }

    /// <summary>
    /// Gets or sets the default event store name.
    /// </summary>
    public string? EventStore { get; set; }

    /// <summary>
    /// Gets or sets the default namespace name.
    /// </summary>
    public string? Namespace { get; set; }

    /// <summary>
    /// Gets or sets the client ID for client_credentials authentication.
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Gets or sets the client secret for client_credentials authentication.
    /// </summary>
    public string? ClientSecret { get; set; }

    /// <summary>
    /// Gets or sets the cached access token from a previous login.
    /// </summary>
    public string? AccessToken { get; set; }

    /// <summary>
    /// Gets or sets the token expiry time in UTC ISO-8601 format.
    /// </summary>
    public string? TokenExpiry { get; set; }

    /// <summary>
    /// Gets or sets the normalized host and port that issued the login token.
    /// </summary>
    public string? TokenServer { get; set; }

    /// <summary>
    /// Gets or sets the version of the saved token's TLS endpoint binding.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TokenBindingVersion { get; set; }

    /// <summary>
    /// Gets or sets the fingerprint of the TLS trust settings used for the saved login.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TokenTlsTrustBinding { get; set; }

    /// <summary>
    /// Gets or sets the username of the currently logged-in user.
    /// </summary>
    public string? LoggedInUser { get; set; }
}
