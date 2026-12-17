// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Ai.Usage;

/// <summary>
/// Options for analyzing local agent session logs.
/// </summary>
public sealed class AiUsageSettings : GlobalSettings
{
    /// <summary>Gets or sets the directory to scan for session files.</summary>
    [CommandOption("--path <DIR>")]
    [Description("Session log directory. Defaults to PI_CODING_AGENT_SESSION_DIR, then ~/.pi/agent/sessions")]
    public string? Path { get; set; }

    /// <summary>Gets or sets the earliest start date or time to include.</summary>
    [CommandOption("--since <DATE>")]
    [Description("Include sessions started on or after this UTC ISO date or date-time")]
    public string? Since { get; set; }

    /// <summary>Gets or sets a value indicating whether to include the per-session index.</summary>
    [CommandOption("--sessions")]
    [Description("Include a redacted per-session index without prompt or tool text")]
    public bool Sessions { get; set; }

    /// <summary>Gets or sets the minimum count for reporting a repeated call.</summary>
    [CommandOption("--repeat-threshold <N>")]
    [Description("Minimum identical calls within a session to report a loop (at least 2)")]
    [DefaultValue(5)]
    public int RepeatThreshold { get; set; } = 5;

    internal DateTimeOffset? SinceUtc => DateTimeOffset.TryParseExact(
        Since,
        ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"],
        CultureInfo.InvariantCulture,
        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
        out var since) ? since : null;

    /// <inheritdoc/>
    public override ValidationResult Validate()
    {
        if (RepeatThreshold < 2) return ValidationResult.Error("--repeat-threshold must be at least 2.");
        if (Since is not null && SinceUtc is null) return ValidationResult.Error("--since must be a UTC ISO date or date-time.");
        return base.Validate();
    }
}
