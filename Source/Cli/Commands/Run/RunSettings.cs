// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Cli.Commands.Screenplay;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Settings for the run command.
/// </summary>
public class RunSettings : ScreenplayDiagnosticSettings
{
    /// <summary>
    /// Gets or sets the Screenplay file, or the folder of Screenplay files, to run. Defaults to the current directory.
    /// </summary>
    [CommandArgument(0, "[PATH]")]
    [Description("Screenplay (.play) file, or folder of Screenplay files, to run. Folders are searched recursively. Defaults to the current directory.")]
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets the cratis/stage image tag to run.
    /// </summary>
    /// <remarks>
    /// Defaults to the Stage release this CLI renders with rather than to a moving tag, so the sandbox reading
    /// the artifacts is the one they were planned for. See <see cref="StageContainer.DefaultTag"/>.
    /// </remarks>
    [CommandOption("--tag <TAG>")]
    [Description("The cratis/stage image tag to run. Defaults to the Stage version this CLI renders with.")]
    public string Tag { get; set; } = StageContainer.DefaultTag;

    /// <summary>
    /// Gets or sets the Stage runtime engine, or null to use semantic.
    /// </summary>
    [CommandOption("--engine <ENGINE>")]
    [Description("Stage runtime engine: semantic (default) or eventmodel (explicit fallback), case-insensitive.")]
    public string? Engine { get; set; }

    /// <summary>
    /// Gets or sets explicit settings relative to the Stage configuration section.
    /// </summary>
    [CommandOption("--stage-setting <KEY=VALUE>")]
    [Description("Set Stage configuration (repeatable), for example Sandbox:Users=true. Use colon-separated keys without the Stage prefix. Not for secrets.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for repeatable options.")]
    public string[] StageSettings { get; set; } = [];

    /// <summary>
    /// Gets or sets the optional sample data pack to seed into the disposable sandbox.
    /// </summary>
    [CommandOption("--sample-data [PACK]")]
    [Description("Seed user-authored sample data into the disposable sandbox. Uses profile bindings and active pack when PACK is omitted.")]
    public FlagValue<string> SampleData { get; set; } = new();

    /// <summary>
    /// Gets or sets the host port to publish the Stage API on.
    /// </summary>
    [CommandOption("--port <PORT>")]
    [Description("Host port to publish the Stage API on.")]
    [DefaultValue(9090)]
    public int Port { get; set; } = 9090;

    /// <summary>
    /// Gets or sets the host port to publish the Chronicle Workbench on.
    /// </summary>
    [CommandOption("--workbench-port <PORT>")]
    [Description("Host port to publish the Chronicle Workbench on.")]
    [DefaultValue(35000)]
    public int WorkbenchPort { get; set; } = 35000;

    /// <summary>
    /// Gets or sets a value indicating whether standalone Stage ports are published beyond loopback.
    /// </summary>
    [CommandOption("--allow-remote")]
    [Description("Publish the unauthenticated sandbox's Stage API and Workbench on all IPv4 host interfaces instead of loopback. An explicit local sandbox choice, not added authentication. Does not change authenticated-stack bindings.")]
    [DefaultValue(false)]
    public bool AllowRemote { get; set; }

    /// <summary>
    /// Gets or sets the approved package set document for custom runtime packages.
    /// </summary>
    [CommandOption("--package-set <FILE>")]
    [Description("Approved package set (JSON) naming the custom runtime packages the ui profile may use, beyond core, scene.web and Cratis.Components. The Stage loads exactly these packages at runtime from their browser (ES module) builds.")]
    public string? PackageSet { get; set; }

    /// <summary>
    /// Gets or sets the folder holding the browser build of each approved package.
    /// </summary>
    [CommandOption("--packages <FOLDER>")]
    [Description("Folder holding a folder for each approved package, named by its npm name (for example ./node_modules). Defaults to the folder the package set is in. Only the approved packages' folders are mounted, read-only.")]
    public string? Packages { get; set; }

    /// <summary>
    /// Gets or sets the short form of <c language="csharp">--environment</c>.
    /// </summary>
    [CommandOption("-e <NAME>")]
    [Description("Environment to run with (short for --environment): the values for the model's identity providers and mail server. Defaults to 'development'.")]
    public string? EnvironmentShort { get; set; }

    /// <summary>
    /// Gets or sets the host port to publish AuthProxy on, which is the application's address when the model declares authentication.
    /// </summary>
    [CommandOption("--auth-port <PORT>")]
    [Description("Host port to publish AuthProxy on when the model declares authentication. This is the address to open instead of the Stage API.")]
    [DefaultValue(8080)]
    public int AuthPort { get; set; } = 8080;

    /// <summary>
    /// Gets or sets the host port to publish the onboarding lobby on.
    /// </summary>
    [CommandOption("--lobby-port <PORT>")]
    [Description("Host port the onboarding lobby is reached on when the model declares onboarding. It is AuthProxy's second port: the same host name as the application, so the sign-in is shared.")]
    [DefaultValue(8081)]
    public int LobbyPort { get; set; } = 8081;

    /// <summary>
    /// Gets or sets the cratis/authproxy image tag to run.
    /// </summary>
    [CommandOption("--authproxy-tag <TAG>")]
    [Description("The cratis/authproxy image tag to run when the model declares authentication.")]
    public string AuthProxyTag { get; set; } = RunStackDefaults.AuthProxyTag;

    /// <summary>
    /// Gets or sets the Ante image tag to run.
    /// </summary>
    [CommandOption("--ante-tag <TAG>")]
    [Description("The ghcr.io/cratis/ante image tag to run when the model declares onboarding.")]
    public string AnteTag { get; set; } = RunStackDefaults.AnteTag;

    /// <summary>
    /// Gets or sets a value indicating whether the container's own output should be streamed.
    /// </summary>
    [CommandOption("--verbose")]
    [Description("Stream the container's output instead of showing startup progress.")]
    [DefaultValue(false)]
    public bool Verbose { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the command exits once the Stage is ready, leaving the sandbox running.
    /// </summary>
    [CommandOption("--detach")]
    [Description("Wait until the Stage is ready, print its addresses and exit, leaving the sandbox running. Stop it with cratis stop.")]
    [DefaultValue(false)]
    public bool Detach { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the model is verified in a disposable sandbox and one report is written.
    /// </summary>
    [CommandOption("--verify")]
    [Description("Verify the model: compile it, check Cratis target admission, start a disposable Stage, run the specs, optionally make one command and one query call, stop the sandbox and write one report. Combine with -o json.")]
    [DefaultValue(false)]
    public bool Verify { get; set; }

    /// <summary>
    /// Gets or sets the command the verification calls once.
    /// </summary>
    [CommandOption("--verify-command <NAME>")]
    [Description("With --verify, call this command once on the running Stage. The name is as listed by the Stage's /stage/routes.")]
    public string? VerifyCommand { get; set; }

    /// <summary>
    /// Gets or sets the JSON object sent to the verification command.
    /// </summary>
    [CommandOption("--verify-args <JSON>")]
    [Description("With --verify-command, the JSON object sent as the command's body. Defaults to {}.")]
    public string? VerifyArguments { get; set; }

    /// <summary>
    /// Gets or sets the query the verification calls once.
    /// </summary>
    [CommandOption("--verify-query <NAME>")]
    [Description("With --verify, call this query once on the running Stage. The name is as listed by the Stage's /stage/routes.")]
    public string? VerifyQuery { get; set; }

    /// <summary>
    /// Gets or sets the JSON object of scalar parameters sent to the verification query.
    /// </summary>
    [CommandOption("--verify-params <JSON>")]
    [Description("With --verify-query, a JSON object of scalar values sent as the query string. Defaults to none.")]
    public string? VerifyParameters { get; set; }

    /// <summary>
    /// Gets or sets how many seconds to wait for the Stage to become ready.
    /// </summary>
    [CommandOption("--timeout <SECONDS>")]
    [Description("Seconds to wait for the Stage to become ready before stopping it and exiting with a server error. Defaults to 300 with --detach or --verify; foreground runs wait indefinitely unless set.")]
    public int? Timeout { get; set; }

    /// <summary>
    /// Gets how long to wait for the Stage to become ready, or null to wait indefinitely.
    /// </summary>
    public TimeSpan? ReadinessTimeout
    {
        get
        {
            if (Timeout is { } seconds) return TimeSpan.FromSeconds(seconds);
            return Detach || Verify ? TimeSpan.FromSeconds(300) : null;
        }
    }

    /// <summary>
    /// Builds a semantic-engine retry command preserving non-default runtime options.
    /// </summary>
    /// <returns>The command to run from the same working directory.</returns>
    public string SemanticCommand()
    {
        var arguments = new List<string> { "cratis run", Quote(Path ?? Directory.GetCurrentDirectory()), "--engine semantic" };
        arguments.AddRange(RuntimeRetryArguments());
        arguments.AddRange(PackageRetryArguments());
        arguments.AddRange(EnvironmentRetryArguments());
        if (Verbose) arguments.Add("--verbose");
        arguments.AddRange(RemoteAccessArguments());
        arguments.AddRange(StageSettings.Where(setting => !setting.StartsWith("Runtime:Engine=", StringComparison.OrdinalIgnoreCase)).Select(setting => $"--stage-setting {Quote(setting)}"));

        return string.Join(' ', arguments);
    }

    /// <inheritdoc/>
    public override ValidationResult Validate()
    {
        var error = SettingsError();
        if (error is null) return base.Validate();

        // A verification reports a settings error inside its one report, so it is not refused here.
        return Verify ? ValidationResult.Success() : ValidationResult.Error(error);
    }

    /// <summary>
    /// Finds what is wrong with the settings.
    /// </summary>
    /// <returns>The error, or null when the settings are consistent.</returns>
    internal string? SettingsError()
    {
        if (Run.StageSettings.Error(StageSettings) is { } error) return error;
        Engine = Engine?.ToLowerInvariant();
        if (Timeout is <= 0) return "--timeout must be greater than zero.";
        if (RunVerifySettings.Error(this) is { } verifyError) return verifyError;
        return Engine is null || string.Equals(Engine, "eventmodel", StringComparison.Ordinal) || string.Equals(Engine, "semantic", StringComparison.Ordinal)
            ? null
            : "--engine must be one of: eventmodel, semantic.";
    }

    static string Quote(string value)
    {
        if (value.Length > 0 && value.All(IsUnquotedCharacter)) return value;
        if (!OperatingSystem.IsWindows()) return $"'{value.Replace("'", "'\\''", StringComparison.Ordinal)}'";
        var escaped = value.Replace("`", "``", StringComparison.Ordinal).Replace("\"", "`\"", StringComparison.Ordinal).Replace("$", "`$", StringComparison.Ordinal);

        return $"\"{escaped}\"";
    }

    static bool IsUnquotedCharacter(char character) =>
        char.IsLetterOrDigit(character) || IsUnquotedPunctuation(character);

    static bool IsUnquotedPunctuation(char character) =>
        character is '/' or '.' or '-' or '_' or ':' or '@' || IsWindowsSeparator(character);

    static bool IsWindowsSeparator(char character) => OperatingSystem.IsWindows() && character == '\\';

    IEnumerable<string> RuntimeRetryArguments()
    {
        if (Port != 9090) yield return $"--port {Port.ToString(CultureInfo.InvariantCulture)}";
        if (WorkbenchPort != 35000) yield return $"--workbench-port {WorkbenchPort.ToString(CultureInfo.InvariantCulture)}";
        if (!string.Equals(Tag, StageContainer.DefaultTag, StringComparison.Ordinal)) yield return $"--tag {Quote(Tag)}";
    }

    IEnumerable<string> PackageRetryArguments()
    {
        if (PackageSet is not null) yield return $"--package-set {Quote(PackageSet)}";
        if (Packages is not null) yield return $"--packages {Quote(Packages)}";
    }

    IEnumerable<string> EnvironmentRetryArguments()
    {
        if (EnvironmentShort is not null) yield return $"-e {Quote(EnvironmentShort)}";
        if (AuthPort != 8080) yield return $"--auth-port {AuthPort.ToString(CultureInfo.InvariantCulture)}";
    }

    IEnumerable<string> RemoteAccessArguments() => AllowRemote ? ["--allow-remote"] : [];
}
