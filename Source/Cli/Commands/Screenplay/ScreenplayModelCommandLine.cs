// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

internal static class ScreenplayModelCommandLine
{
    internal static bool IsModelCommand(IReadOnlyList<string> args) =>
        (args.Count >= 1 && string.Equals(args[0], "specs", StringComparison.OrdinalIgnoreCase)) ||
        (args.Count >= 2 && string.Equals(args[0], "screenplay", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(args[1], "export", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[1], "diff", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[1], "rename", StringComparison.OrdinalIgnoreCase)));

    internal static bool IsValid(CommandContext context, params string[] switches) => IsValid(context, 2, switches);

    internal static bool IsValid(CommandContext context, int commandTokens, params string[] switches)
    {
        // The command's own name occupies commandTokens leading arguments: two for "screenplay <sub>", one for a
        // top-level command such as "specs".
        if (context.Remaining.Raw.Count > 0 || context.Remaining.Parsed.Count > 0) return false;

        // Spectre owns binding; inspect only the option tokens it can silently collapse.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return Options(context, commandTokens).All(option => switches.Contains(option, StringComparer.Ordinal) && seen.Add(option));
    }

    internal static int Refuse(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }

    static IEnumerable<string> Options(CommandContext context, int commandTokens) => context.Arguments.Skip(commandTokens)
        .TakeWhile(argument => argument != "--")
        .Where(argument => argument.StartsWith('-'))
        .Select(argument => argument.Split(['=', ':'], 2)[0])
        .Select(option => option switch { "-o" => "--output", "-q" => "--quiet", "-y" => "--yes", _ => option });
}
