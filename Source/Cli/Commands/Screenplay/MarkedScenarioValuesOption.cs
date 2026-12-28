// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Interprets the marked-scenario-values option shared by source generation and the viewer.
/// </summary>
static class MarkedScenarioValuesOption
{
    /// <summary>
    /// Describes the accepted values and the generator's default.
    /// </summary>
    public const string Description = "With Arc source generation, leave-out omits scenarios that state marked values; keep retains those values when the scenario can otherwise be stated faithfully. By default, values marked with PII, Encrypted or NotAudited can appear.";

    /// <summary>
    /// Resolves a supplied value, leaving the generator's default unset when omitted.
    /// </summary>
    /// <param name="value">The command-line value.</param>
    /// <returns>The generator's choice, or null if none was resolved.</returns>
    public static MarkedScenarioValues? Resolve(string? value) => value switch
    {
        "leave-out" => MarkedScenarioValues.LeaveOut,
        "keep" => MarkedScenarioValues.Keep,
        _ => null
    };

    /// <summary>
    /// Rejects a supplied value that is not one of the supported choices.
    /// </summary>
    /// <param name="value">The command-line value.</param>
    /// <returns>The option validation result.</returns>
    public static ValidationResult Validate(string? value) => value is null || Resolve(value).HasValue
        ? ValidationResult.Success()
        : ValidationResult.Error("--marked-scenario-values must be one of: leave-out, keep.");
}
