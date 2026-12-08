// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Registration;

namespace Cratis.Cli;

/// <summary>
/// Global settings shared by all CLI commands.
/// </summary>
public class GlobalSettings : CommandSettings
{
    /// <summary>
    /// Gets or sets the output format.
    /// </summary>
    [CommandOption("-o|--output <FORMAT>")]
    [DynamicOptionCompletion("output-formats")]
    [Description("Output format: table (rich terminal), plain (tab-separated), json, or json-compact (compact JSON)")]
    [DefaultValue(OutputFormats.Auto)]
    public string Output { get; set; } = OutputFormats.Auto;

    /// <summary>
    /// Gets or sets a value indicating whether quiet mode is enabled.
    /// When enabled, only key identifiers are emitted, one per line, with no headers or decoration.
    /// </summary>
    [CommandOption("-q|--quiet")]
    [Description("Quiet mode: output only key identifiers, one per line. Suppresses messages and formatting.")]
    [DefaultValue(false)]
    public bool Quiet { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether confirmation prompts should be skipped.
    /// Required for destructive commands in non-interactive environments.
    /// </summary>
    [CommandOption("-y|--yes")]
    [Description("Skip confirmation prompts (assume yes); required for non-interactive destructive commands")]
    [DefaultValue(false)]
    public bool Yes { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether debug output should be written to stderr.
    /// When enabled, prints resolved config path, context, connection string (credentials redacted), and RPC timing.
    /// </summary>
    [CommandOption("--debug")]
    [Description("Print debug information to stderr: resolved config path, context, connection string, and RPC timing")]
    [DefaultValue(false)]
    public bool Debug { get; set; }

    /// <summary>
    /// Gets or sets the project environment to use for commands that read environment configuration.
    /// </summary>
    [CommandOption("--environment <NAME>")]
    [Description("Project environment to use (.cratis/environments/<name>.yaml). Overrides CRATIS_ENVIRONMENT and the selection made with 'cratis env select'; the default is 'development'.")]
    public string? SelectedEnvironmentName { get; set; }

    /// <summary>
    /// Returns true when the process is running inside a supported AI agent environment.
    /// Used to tune default output formats — compact JSON rather than indented JSON.
    /// </summary>
    /// <returns>True if an AI agent environment is detected.</returns>
    public static bool IsAiAgentEnvironment() => AiAgentEnvironment.IsDetected();

    /// <summary>
    /// Returns true when the process can safely prompt a person for input.
    /// </summary>
    /// <returns>True when input and output are interactive and no AI agent environment is detected.</returns>
    public static bool IsInteractiveEnvironment() =>
        IsInteractiveEnvironment(AnsiConsole.Profile.Capabilities.Interactive, AnsiConsole.Profile.Out.IsTerminal);

    /// <summary>
    /// Resolves the effective output format, using auto-detection when set to "auto".
    /// </summary>
    /// <returns>The resolved output format name.</returns>
    public string ResolveOutputFormat()
    {
        if (Quiet)
        {
            // When an explicit JSON format is also requested, output JSON array of identifiers.
            if (string.Equals(Output, OutputFormats.Json, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Output, OutputFormats.JsonCompact, StringComparison.OrdinalIgnoreCase))
            {
                return OutputFormats.JsonQuiet;
            }
            return OutputFormats.Quiet;
        }

        if (string.Equals(Output, OutputFormats.JsonCompact, StringComparison.OrdinalIgnoreCase))
        {
            return OutputFormats.JsonCompact;
        }

        if (!string.Equals(Output, OutputFormats.Auto, StringComparison.OrdinalIgnoreCase))
        {
            return Output.ToLowerInvariant();
        }

        // When running inside an AI agent environment, default to compact JSON.
        // LLMs are trained on JSON and handle named fields reliably; plain (tab-separated) loses
        // nested structure and requires column-position memory. For commands where plain is dramatically
        // smaller (events get, event-types list, projections list), the LlmContext output guidance
        // instructs the AI to add -o plain explicitly — keeping that opt-in rather than the default.
        if (IsAiAgentEnvironment())
        {
            return OutputFormats.JsonCompact;
        }

        // Honor the NO_COLOR convention (https://no-color.org/): when set, fall back to plain
        // tab-separated output rather than ANSI-colored tables.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")))
        {
            return OutputFormats.Plain;
        }

        return Console.IsOutputRedirected ? OutputFormats.Json : OutputFormats.Table;
    }

    internal static GlobalSettings FromArguments(string[] args)
    {
        var settings = new GlobalSettings();
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] == "--") break;
            var option = args[index].Split('=', 2);
            switch (option[0])
            {
                case "--debug": settings.Debug = true; break;
                case "-q" or "--quiet": settings.Quiet = true; break;
                case "-o" or "--output": settings.Output = option.Length == 2 ? option[1] : args.ElementAtOrDefault(++index) ?? OutputFormats.Auto; break;
            }
        }
        return settings;
    }

    internal static bool IsInteractiveEnvironment(bool interactionSupported, bool outputIsTerminal) =>
        IsInteractiveEnvironment(
            interactionSupported,
            outputIsTerminal,
            IsAiAgentEnvironment(),
            AiAgentEnvironment.IsNonInteractiveRequested());

    internal static bool IsInteractiveEnvironment(bool interactionSupported, bool outputIsTerminal, bool aiAgentDetected, bool nonInteractiveRequested) =>
        interactionSupported && outputIsTerminal && !aiAgentDetected && !nonInteractiveRequested;
}
