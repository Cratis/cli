// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Cratis.Cli.for_SpecsCommand;

/// <summary>
/// What one run of the command returned.
/// </summary>
/// <param name="ExitCode">The exit code it returned.</param>
/// <param name="Output">What it wrote to standard output.</param>
/// <param name="Error">What it wrote to standard error.</param>
public sealed record CommandOutcome(int ExitCode, IReadOnlyList<byte> Output, string Error)
{
    /// <summary>
    /// Gets the output parsed as the JSON report.
    /// </summary>
    public JsonElement Report => JsonElement.Parse([.. Output]);

    /// <summary>
    /// Gets the output as text.
    /// </summary>
    public string Text => Encoding.UTF8.GetString([.. Output]);

    /// <summary>
    /// Gets the non-empty lines of the output.
    /// </summary>
    public IReadOnlyList<string> Lines => Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
