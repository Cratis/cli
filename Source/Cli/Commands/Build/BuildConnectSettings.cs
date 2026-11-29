// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// Options for connecting this machine to Studio as a builder.
/// </summary>
public sealed class BuildConnectSettings : GlobalSettings
{
    /// <summary>
    /// The retired environment variable that carried Studio's MCP client secret; workloads never inherit it.
    /// </summary>
    internal const string McpSecretVariable = "CRATIS_STUDIO_MCP_SECRET";

    /// <summary>
    /// Gets or sets the Studio address.
    /// </summary>
    [CommandOption("--studio [URL]")]
    [Description("The Studio to connect to. Leave the address out for the hosted Studio (https://app.cratis.studio); give it only for another Studio.")]
    public FlagValue<string> Studio { get; set; } = new();

    /// <summary>
    /// Gets or sets the organization.
    /// </summary>
    [CommandOption("--organization <NAME>")]
    [Description("The organization's name in Studio, as shown in its builder address.")]
    public string? Organization { get; set; }

    /// <summary>
    /// Gets or sets what maintainers see the builder as.
    /// </summary>
    [CommandOption("--name <NAME>")]
    [Description("What maintainers see this builder as. Defaults to the machine's name.")]
    public string? Name { get; set; }

    /// <summary>Gets or sets the deprecated option, retained only for command-line compatibility.</summary>
    [CommandOption("--mcp-client-id <ID>")]
    [Description("Deprecated and ignored. Studio now uses browser sign-in.")]
    public string? McpClientId { get; set; }

    /// <summary>
    /// Gets or sets the trusted Identity issuer for a custom Studio.
    /// </summary>
    [CommandOption("--mcp-issuer <URL>")]
    [Description("The exact trusted HTTPS Identity issuer for a custom Studio, including its trailing slash if present.")]
    public string? McpIssuer { get; set; }

    /// <summary>
    /// Gets or sets the address of Studio's MCP server.
    /// </summary>
    [CommandOption("--mcp-url <URL>")]
    [Description("The address of Studio's MCP server. Defaults to the one Studio names, or https://mcp.cratis.studio.")]
    public string? McpUrl { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to register again.
    /// </summary>
    [CommandOption("--force")]
    [Description("Register this machine again even when it is already registered, for example after it was removed in Studio.")]
    public bool Force { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to return without waiting for approval.
    /// </summary>
    [CommandOption("--no-wait")]
    [Description("Return once registered, without waiting for a maintainer to approve the builder.")]
    public bool NoWait { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether plaintext credential storage is allowed.
    /// </summary>
    [CommandOption("--insecure-file-store")]
    [Description("Store the builder token in a 0600 file instead of the operating system's credential store.")]
    public bool InsecureFileStore { get; set; }

    internal void WarnIfDeprecated(TextWriter warnings)
    {
        if (McpClientId is not null || Environment.GetEnvironmentVariable(McpSecretVariable) is not null)
            warnings.WriteLine("Deprecated Studio credential settings are ignored. Use browser sign-in with `cratis build connect`.");
    }
}
