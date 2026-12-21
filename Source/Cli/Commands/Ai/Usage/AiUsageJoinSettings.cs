// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

/// <summary>
/// Options for joining local usage with GitHub.
/// </summary>
public sealed class AiUsageJoinSettings : AiUsageSettings
{
    /// <summary>Gets or sets a value indicating whether to skip GitHub enrichment.</summary>
    [CommandOption("--offline")]
    [Description("Only join local attribution; do not run gh")]
    public bool Offline { get; set; }

    /// <summary>Gets or sets the optional CSV file to write.</summary>
    [CommandOption("--csv <FILE>")]
    [Description("Write join rows to a CSV file in an existing directory")]
    public string? Csv { get; set; }

    /// <summary>Gets or sets the timeout in seconds for each gh request.</summary>
    [CommandOption("--timeout <SECONDS>")]
    [Description("Timeout per gh request, in seconds")]
    [DefaultValue(30)]
    public int Timeout { get; set; } = 30;

    /// <inheritdoc/>
    public override ValidationResult Validate()
    {
        if (Timeout <= 0 || TimeSpan.FromSeconds(Timeout).TotalMilliseconds >= uint.MaxValue)
        {
            return ValidationResult.Error("--timeout must be a positive number of seconds within the supported timer range.");
        }
        return base.Validate();
    }
}
