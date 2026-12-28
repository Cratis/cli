// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using Cratis.Cli.Commands.Chronicle;

namespace Cratis.Cli.Commands.LlmContext;

/// <summary>
/// Outputs a machine-readable description of all CLI capabilities for AI agents.
/// </summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("llm-context", "Output CLI capabilities as JSON for AI agent consumption", ExcludeFromLlm = true)]
[CliExample("llm-context")]
[LlmOutputAdvice("json", "Always outputs JSON regardless of --output flag.")]
public partial class LlmContextCommand : AsyncCommand<LlmContextSettings>
{
#pragma warning disable MA0136
    internal const string JsonSchema = /*lang=json,strict*/ """
        {
          "$schema": "https://json-schema.org/draft-07/schema",
          "title": "cratis llm-context",
          "description": "Machine-readable capability descriptor emitted by 'cratis llm-context'.",
          "type": "object",
          "properties": {
            "tool": { "type": "string" },
            "version": { "type": "string" },
            "description": { "type": "string" },
            "globalOptions": { "type": "array", "items": { "$ref": "#/$defs/option" } },
            "commandGroups": { "type": "array", "items": { "$ref": "#/$defs/commandGroup" } },
            "connectionInfo": { "$ref": "#/$defs/connectionInfo" },
            "tips": { "type": "array", "items": { "type": "string" } },
            "outputFormatGuidance": { "$ref": "#/$defs/outputFormatGuidance" }
          },
          "$defs": {
            "option": {
              "type": "object",
              "properties": {
                "name": { "type": "string", "description": "Option name(s), e.g. '-e, --event-store' or '<EVENT_SOURCE_ID>'" },
                "type": { "type": "string", "description": "Value type: string, bool, int, enum" },
                "description": { "type": "string" }
              },
              "required": ["name", "type", "description"]
            },
            "command": {
              "type": "object",
              "properties": {
                "name": { "type": "string" },
                "description": { "type": "string" },
                "effect": { "$ref": "#/$defs/commandEffect" },
                "requiresConfirmation": { "type": "boolean", "description": "True when the command prompts for confirmation in an interactive terminal and fails with a validation error in a non-interactive environment unless --yes is given." },
                "inheritedOptions": { "type": "array", "items": { "$ref": "#/$defs/option" }, "description": "Options inherited from parent groups. Absent when hoisted to the group level." },
                "arguments": { "type": "array", "items": { "$ref": "#/$defs/option" }, "description": "Positional arguments named with angle brackets, e.g. <EVENT_SOURCE_ID>." },
                "options": { "type": "array", "items": { "$ref": "#/$defs/option" }, "description": "Named flags starting with '-'." }
              },
              "required": ["name", "description", "effect", "requiresConfirmation"]
            },
            "commandEffect": {
              "type": "string",
              "enum": ["read-only", "local", "mutating", "destructive"],
              "description": "The strongest state change the command can make. read-only: observes only. local: changes only the local machine (CLI configuration and contexts, cached credentials, files in the working directory, shell configuration, installed tools, local containers). mutating: changes Chronicle server or store state without removing or resetting it. destructive: removes or resets Chronicle server or store state. Options such as --dry-run may lower the effect of a single run, never raise it. Incidental caches the CLI keeps for itself (tokens, update checks) do not count."
            },
            "commandGroup": {
              "type": "object",
              "properties": {
                "name": { "type": "string" },
                "description": { "type": "string" },
                "inheritedOptions": { "type": "array", "items": { "$ref": "#/$defs/option" }, "description": "Options shared by all commands in this group, hoisted here to avoid repetition." },
                "commands": { "type": "array", "items": { "$ref": "#/$defs/command" } },
                "subGroups": { "type": "array", "items": { "$ref": "#/$defs/commandGroup" } }
              },
              "required": ["name", "description"]
            },
            "connectionInfo": {
              "type": "object",
              "properties": {
                "defaultConnectionString": { "type": "string" },
                "environmentVariable": { "type": "string" },
                "configFile": { "type": "string" },
                "precedence": { "type": "array", "items": { "type": "string" } }
              }
            },
            "outputFormatGuidance": {
              "type": "object",
              "properties": {
                "summary": { "type": "string" },
                "perCommand": { "type": "array", "items": { "$ref": "#/$defs/commandOutputAdvice" } }
              }
            },
            "commandOutputAdvice": {
              "type": "object",
              "properties": {
                "command": { "type": "string" },
                "format": { "type": "string" },
                "reason": { "type": "string" }
              }
            }
          }
        }
        """;
#pragma warning restore MA0136

    internal static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, LlmContextSettings settings, CancellationToken cancellationToken)
    {
        var topic = settings.Topic;
        if (HasConflictingModes(settings))
        {
            return Task.FromResult(WriteValidationError(settings.ResolveOutputFormat(), "Choose one of --schema, --index, --full or --topic."));
        }

        if (settings.Schema)
        {
            Console.WriteLine(JsonSchema);
        }
        else if (settings.Index)
        {
            WriteIndex(settings.ResolveOutputFormat());
        }
        else if (!string.IsNullOrEmpty(topic))
        {
            return Task.FromResult(WriteTopic(topic, settings.ResolveOutputFormat()));
        }
        else
        {
            Console.WriteLine(BuildDescriptorJson());
        }

        return Task.FromResult(ExitCodes.Success);
    }

    /// <summary>
    /// Builds the LLM context descriptor and serializes it to a JSON string.
    /// </summary>
    /// <returns>The JSON string.</returns>
    internal static string BuildDescriptorJson() =>
        JsonSerializer.Serialize(BuildDescriptor(), SerializerOptions);

    /// <summary>
    /// Builds the complete command catalog.
    /// </summary>
    /// <returns>The live command catalog.</returns>
    internal static LlmContextDescriptor BuildDescriptor() => new()
    {
        Tool = "cratis",
        Version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "0.0.0",
        Description = "Cratis CLI: model applications in Screenplay (start with `cratis screenplay guide`), validate, render and run them on Stage, and operate Chronicle event stores over gRPC.",
        GlobalOptions =
        [
            new OptionDescriptor("--server", "string", "Chronicle server connection string (e.g. chronicle://localhost:35000). Only commands that connect to Chronicle accept it; other commands refuse it."),
            new OptionDescriptor("-o, --output", "string", "Output format: table (rich terminal table), plain (tab-separated), json (indented), or json-compact (compact JSON). Current auto-detection uses table in interactive terminals, json for redirected output, plain with NO_COLOR, and json-compact for recognized tool-environment markers. Select a format explicitly for automation."),
            new OptionDescriptor("-q, --quiet", "bool", "Quiet mode: output only key identifiers, one per line. Use for bounded selection or inspection; review scope before passing an identifier to a state-changing command."),
            new OptionDescriptor("-y, --yes", "bool", "Skip confirmation prompts (assume yes). Required for non-interactive state-changing commands; use only with a bounded target, authorization, current state, and recovery procedure."),
        ],
        CommandGroups = BuildDiscoveredCommandGroups(),
        ConnectionInfo = new ConnectionInfoDescriptor
        {
            DefaultConnectionString = "chronicle://<client>:<secret>@localhost:35000",
            EnvironmentVariable = CliDefaults.ConnectionStringEnvVar,
            ConfigFile = CliConfiguration.GetConfigPath(),
            Precedence = ["--server flag", "CHRONICLE_CONNECTION_STRING env var", "config file", "default (localhost:35000)"],
        },
        Tips =
        [
            "A recognized tool-environment marker may select json-compact. Use -o explicitly for automation. Plain output is tab-separated; output size depends on the command, version, and returned data.",
            "Use -o json or -o json-compact for show/detail commands where you need nested structure: observers show, projections show, failed-partitions show, read-models get, config show, auth status. See per-command output guidance for the full list.",
            "Enums in JSON output serialize as human-readable names (e.g. 'Client', 'Projection') rather than integers.",
            "Pipe plain output through grep/awk for filtering; use --output json with jq only when structured parsing is essential.",
            "Set a default server with: cratis context set-value server chronicle://myhost:35000",
            "Most chronicle commands require --event-store and --namespace; when omitted they fall back to the active context's values, then to 'default' / 'Default'. An explicitly passed value always wins, even when it equals the built-in default name. Groups that require them declare inheritedOptions at the group level — do not re-add those options to the command arguments.",
            "Use 'cratis chronicle observers list --type reactor' to filter by observer type.",
            "Use 'cratis version -o json' to check CLI/server contract compatibility programmatically.",
            "Use 'cratis update' to update the CLI to the latest version without remembering the NuGet package name.",
            "Use --quiet (-q) to get identifiers for bounded selection or inspection: cratis chronicle observers list -q | head -n 5. Confirm scope before a state-changing command.",
            "Use --yes (-y) only after the exact state-changing target, authorization, current state, and recovery procedure are bounded. Replay, retry, and remove prompt in interactive terminals.",
            "Every command declares 'effect', the strongest state change it can make: 'read-only' observes only; 'local' changes only this machine (CLI configuration and contexts, cached credentials, working-directory files, shell configuration, installed tools, local containers); 'mutating' changes Chronicle server or store state without removing it; 'destructive' removes or resets server or store state. Treat anything other than 'read-only' as a state change.",
            "Commands with 'requiresConfirmation': true prompt in interactive terminals and fail with a validation error in non-interactive environments unless --yes is given.",
            "JSON errors include a machine-parseable 'error' code (e.g. 'not_found', 'connection_error', 'server_error', 'authentication_error', 'validation_error', 'unexpected_error') alongside the human-readable 'message' field.",
            "Use 'cratis init' to generate a CHRONICLE.md reference document and the current configured tool-context files for your project.",
            "Use 'cratis completions bash|zsh|fish' to generate shell completion scripts for tab-completion support.",
            "Run 'cratis llm-context --schema' to get the JSON Schema for this output format.",
        ],
        OutputFormatGuidance = new OutputFormatGuidanceDescriptor
        {
            Summary = "A recognized tool-environment marker may select json-compact. Use -o explicitly for automation. Plain is tab-separated; json and json-compact retain the current named structure. Output size depends on the command, version, and returned data.",
            PerCommand = BuildDiscoveredOutputAdvice(),
        },
    };

    static bool HasConflictingModes(LlmContextSettings settings) =>
        (settings.Schema ? 1 : 0) + (settings.Index ? 1 : 0) + (settings.Full ? 1 : 0) + (string.IsNullOrEmpty(settings.Topic) ? 0 : 1) > 1;

    static void WriteIndex(string format)
    {
        var index = CommandIndex.From(BuildDescriptor());
        if (string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) || string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal))
        {
            OutputFormatter.WriteObject(format, index);
        }
        else
        {
            Console.WriteLine(index.AsText());
        }
    }

    static int WriteTopic(string topic, string format)
    {
        var catalog = CatalogTopic.Find(BuildDescriptor(), topic, out var knownGroups);
        if (catalog is null)
        {
            var names = string.Join(", ", knownGroups);
            return WriteValidationError(format, $"No command group or command named '{topic}'.", $"Known groups: {names}. Run 'cratis llm-context --index'.");
        }

        Console.WriteLine(JsonSerializer.Serialize(catalog, SerializerOptions));
        return ExitCodes.Success;
    }

    static int WriteValidationError(string format, string message, string? suggestion = null)
    {
        // The formatter uses Spectre for non-JSON errors; keep those off catalog stdout too.
        var previousConsole = AnsiConsole.Console;
        try
        {
            AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(Console.Error) });
            OutputFormatter.WriteError(format, message, suggestion, ExitCodes.ValidationErrorCode);
        }
        finally
        {
            AnsiConsole.Console = previousConsole;
        }

        return ExitCodes.ValidationError;
    }

    static IReadOnlyList<OptionDescriptor> EventStoreOptions() =>
    [
        new("-e, --event-store", "string", "Event store name (defaults to the context's event store, then 'default')"),
        new("-n, --namespace", "string", "Namespace within the event store (defaults to the context's namespace, then 'Default')"),
    ];
}
