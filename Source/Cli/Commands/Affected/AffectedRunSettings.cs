// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected;

/// <summary>
/// Options for selecting and running tests.
/// </summary>
public sealed class AffectedRunSettings : AffectedSelectSettings
{
    /// <summary>
    /// Gets or sets the folder test results are written to.
    /// </summary>
    [CommandOption("--results-directory <PATH>")]
    [Description("Where TRX result files are written. Default: affected-results")]
    [DefaultValue("affected-results")]
    public string ResultsDirectory { get; set; } = "affected-results";

    /// <summary>
    /// Gets or sets the coverage collector executable.
    /// </summary>
    [CommandOption("--collector <EXECUTABLE>")]
    [Description("The coverage collector used in merge mode to attribute coverage to each test unit: dotnet-coverage or coverlet. Default: dotnet-coverage")]
    [DefaultValue("dotnet-coverage")]
    public string Collector { get; set; } = "dotnet-coverage";

    /// <summary>
    /// Gets or sets how many coverage runs may run at once.
    /// </summary>
    [CommandOption("--parallelism <COUNT>")]
    [Description("How many coverage runs run at once in merge mode. dotnet-coverage only; coverlet always runs one. Default: 1")]
    [DefaultValue(1)]
    public int Parallelism { get; set; } = 1;

    /// <summary>
    /// Gets or sets the test projects to update the maps of.
    /// </summary>
    [CommandOption("--projects <PATHS>")]
    [Description("Comma separated repository relative test project paths whose coverage maps a merge run builds. Default: all of them")]
    public string? Projects { get; set; }

    /// <summary>
    /// Gets or sets how many seconds of inactivity in a spec class are allowed before a warning.
    /// </summary>
    [CommandOption("--spec-hang-warn-seconds <SECONDS>")]
    [Description("Warn once after this many seconds without progress in a spec class. Default: 120")]
    [DefaultValue(120)]
    public int SpecHangWarnSeconds { get; set; } = 120;

    /// <summary>
    /// Gets or sets how many seconds of inactivity in a spec class are allowed before stopping its test process.
    /// </summary>
    [CommandOption("--spec-hang-timeout-seconds <SECONDS>")]
    [Description("Stop a test process after this many seconds without progress in a spec class. Default: 300")]
    [DefaultValue(300)]
    public int SpecHangTimeoutSeconds { get; set; } = 300;

    /// <summary>
    /// Gets or sets a value indicating whether to run without a spec hang watchdog.
    /// </summary>
    [CommandOption("--no-spec-hang-watchdog")]
    [Description("Run with the test runner's original output and without the spec hang watchdog.")]
    public bool NoSpecHangWatchdog { get; set; }

    [CommandOption("--no-build")]
    [Description("Run the output an earlier step built with the same configuration, framework and build arguments, compiling and restoring nothing. A selected project without its output fails. Not for merge mode.")]
    public bool NoBuild { get; set; }

    [CommandOption("--shard <INDEX/COUNT>")]
    [Description("Run one part of the selection, for example 2/4. Every test class belongs to exactly one shard, so COUNT runs with indexes 1 to COUNT together run the selection once. Not for merge mode.")]
    public string? Shard { get; set; }

    /// <inheritdoc/>
    public override ValidationResult Validate()
    {
        if (SpecHangWarnSeconds <= 0)
        {
            return ValidationResult.Error("--spec-hang-warn-seconds must be positive.");
        }

        if (SpecHangTimeoutSeconds <= SpecHangWarnSeconds)
        {
            return ValidationResult.Error("--spec-hang-timeout-seconds must be greater than --spec-hang-warn-seconds.");
        }

        if (Shard is not null)
        {
            try
            {
                global::Cratis.Affected.Shard.Parse(Shard);
            }
            catch (ArgumentException exception)
            {
                return ValidationResult.Error(exception.Message);
            }
        }

        // A merge run builds each project under the coverage collector and writes one map per project from all of its tests.
        if ((NoBuild || Shard is not null) && string.Equals(Mode, "merge", StringComparison.OrdinalIgnoreCase) && !RunAll)
        {
            return ValidationResult.Error("--no-build and --shard cannot be used with --mode merge.");
        }

        return base.Validate();
    }
}
