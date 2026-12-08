// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Spectre.Console.Cli;

namespace Cratis.Cli;

/// <summary>
/// Suggests the canonical invocation for the few unknown commands that people and agents reasonably guess, without routing them.
/// </summary>
internal static partial class UnknownCommandHint
{
    const string ValidateHint = "cratis screenplay validate [PATH]";
    const string SpecsHint = "cratis specs [PATH]";

    [GeneratedRegex("^Unknown command '(?<token>.*)'\\.$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UnknownCommandPattern { get; }

    /// <summary>
    /// Finds the explicit command to suggest for an unknown-command parse error.
    /// </summary>
    /// <param name="exception">The framework error.</param>
    /// <param name="args">The raw arguments that produced the error.</param>
    /// <returns>The canonical invocation to suggest, or null when the error is not a mapped unknown command.</returns>
    internal static string? For(CommandAppException exception, string[] args)
    {
        if (exception is not CommandParseException)
        {
            return null;
        }

        var match = UnknownCommandPattern.Match(exception.Message);
        if (!match.Success)
        {
            return null;
        }

        var unknown = match.Groups["token"].Value;

        // The command path is the run of leading non-option tokens; trailing arguments and options (with or without values) do not matter.
        var leading = args.Where(_ => !(_.StartsWith('-') && _.Contains('='))).TakeWhile(_ => !_.StartsWith('-')).ToArray();
        return leading switch
        {
            [var first, ..] when Same(first, unknown, "validate") => ValidateHint,
            [var first, var second, ..] when Same(first, "screenplay", "screenplay") && Same(second, unknown, "test") => SpecsHint,
            [var first, var second, ..] when Same(first, "screenplay", "screenplay") && second == unknown && IsPath(unknown) => ValidateHint,
            _ => null
        };
    }

    static bool Same(string actual, string observed, string expected) =>
        string.Equals(actual, expected, StringComparison.Ordinal) && string.Equals(observed, expected, StringComparison.Ordinal);

    static bool IsPath(string token) =>
        string.Equals(token, ".", StringComparison.Ordinal) ||
        string.Equals(token, "..", StringComparison.Ordinal) ||
        token.Contains('/') ||
        token.Contains('\\') ||
        token.EndsWith(".play", StringComparison.OrdinalIgnoreCase) ||
        Directory.Exists(token);
}
