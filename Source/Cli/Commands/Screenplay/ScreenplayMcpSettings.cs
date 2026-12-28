// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Settings for the embedded Screenplay MCP server over standard input and output.
/// </summary>
public sealed class ScreenplayMcpSettings : CommandSettings, IHandlesRemainingArguments
{
    /// <summary>
    /// Gets or sets an explicit model directory instead of locating the model in the project.
    /// </summary>
    [CommandArgument(0, "[PATH]")]
    [Description("Model directory. Defaults to the model already in the project, else its Source or src folder when that holds Screenplay workspace state, else a new Screenplay folder.")]
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets the project containing .cratis/ai.json.
    /// </summary>
    [CommandOption("--project-root")]
    [Description("Resolve the model root from this project's .cratis/ai.json.")]
    public string? ProjectRoot { get; set; }

    /// <summary>
    /// Gets or sets the host-provided environment variable containing the absolute project directory.
    /// </summary>
    [CommandOption("--project-root-env")]
    [Description("Read the project directory from a host-provided environment variable.")]
    public string? ProjectRootEnvironment { get; set; }

    /// <inheritdoc/>
    public override ValidationResult Validate()
    {
        if (ProjectRoot is not null && string.IsNullOrWhiteSpace(ProjectRoot))
        {
            return ValidationResult.Error("--project-root needs a directory.");
        }
        if (ProjectRootEnvironment is not null && string.IsNullOrWhiteSpace(ProjectRootEnvironment))
        {
            return ValidationResult.Error("--project-root-env needs an environment variable name.");
        }
        if (new[] { Path, ProjectRoot, ProjectRootEnvironment }.Count(value => value is not null) > 1)
        {
            return ValidationResult.Error("Select only one of [PATH], --project-root, or --project-root-env.");
        }
        if (new[] { "install", "status", "update", "uninstall" }.Contains(Path, StringComparer.Ordinal))
        {
            return ValidationResult.Error($"Desktop management is 'cratis screenplay desktop {Path}'. Use './{Path}' to select a model directory named {Path}.");
        }

        return ValidationResult.Success();
    }
}
