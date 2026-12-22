// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Replaces the target folder with <c language="text">.</c> and the home folder with <c language="text">~</c> in text that people may share.
/// </summary>
/// <param name="targetDirectory">The folder that holds the target.</param>
/// <param name="homeDirectory">The home folder of the user.</param>
/// <param name="platform">The platform that decides separators, casing and path aliases.</param>
internal sealed class LocalPathRedaction(string targetDirectory, string homeDirectory, OSPlatform platform)
{
    const string MacPrivatePrefix = "/private";

    /// <summary>
    /// The folder can follow a file URI or a compiler option (-I/home/ann), but not the rest of another path.
    /// </summary>
    const string Start = @"(?:(?<=(?i:file://(?:localhost)?)/?)|(?<=(?<![\w/\\-])--?[A-Za-z]+)|(?<![\w/\\]))";

    readonly Regex? _target = PatternFor(targetDirectory, platform);
    readonly Regex? _home = PatternFor(homeDirectory, platform);

    /// <summary>
    /// Gets the platform the CLI runs on.
    /// </summary>
    internal static OSPlatform CurrentPlatform
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return OSPlatform.Windows;
            }

            return OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
        }
    }

    /// <summary>
    /// Replaces the folders in a text.
    /// </summary>
    /// <param name="text">The text to replace the folders in.</param>
    /// <returns>The text without the folders.</returns>
    internal string Apply(string text)
    {
        // Use the target first so its paths stay relative even when the target is under the user's home.
        var relative = _target?.Replace(text, ".") ?? text;
        return _home?.Replace(relative, "~") ?? relative;
    }

    static Regex? PatternFor(string directory, OSPlatform platform)
    {
        var isWindows = platform == OSPlatform.Windows;
        var isMac = platform == OSPlatform.OSX;
        char[] separators = isWindows ? ['\\', '/'] : ['/'];
        var path = directory.TrimEnd(separators);
        if (isMac && path.StartsWith($"{MacPrivatePrefix}/", StringComparison.OrdinalIgnoreCase))
        {
            path = path[MacPrivatePrefix.Length..];
        }

        // A drive root is part of every path on it. A folder directly beneath the root, such as /app, looks the same as
        // a route and tells nothing about the user.
        var segments = path.Split(separators);
        if (segments.Length < (isWindows ? 2 : 3))
        {
            return null;
        }

        var options = RegexOptions.CultureInvariant;
        if (isWindows || isMac)
        {
            options |= RegexOptions.IgnoreCase;
        }

        var alias = isMac ? $"(?:{MacPrivatePrefix})?" : string.Empty;
        var folder = string.Join(isWindows ? @"[\\/]+" : "/", segments.Select(SegmentPattern));

        // A folder prefix in a different path is not a match (for example, /home/ann vs /home/anna).
        return new Regex($@"{Start}{alias}{folder}(?![\w-]|\.\w)", options, TimeSpan.FromSeconds(1));
    }

    static string SegmentPattern(string segment)
    {
        var escaped = Uri.EscapeDataString(segment);
        return escaped == segment ? Regex.Escape(segment) : $"(?:{Regex.Escape(segment)}|{Regex.Escape(escaped)})";
    }
}
