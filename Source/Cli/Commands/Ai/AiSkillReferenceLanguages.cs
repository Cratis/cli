// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Decides which language-named skill references a language selection installs.</summary>
static class AiSkillReferenceLanguages
{
    const string ReferencesFolder = "references";
    const string Extension = ".md";

    /// <summary>Checks whether the selected languages allow a skill file.</summary>
    /// <param name="relative">The path relative to the managed root.</param>
    /// <param name="selected">The languages selected in the configuration.</param>
    /// <returns>False only for a reference named for a language that is not selected.</returns>
    internal static bool Allows(string relative, IReadOnlyList<string> selected)
    {
        // A configuration that names no languages constrains nothing, as for profiles.
        if (selected.Count == 0) return true;

        var language = LanguageOf(relative);
        if (language is null) return true;

        return selected.Contains(language, StringComparer.OrdinalIgnoreCase) || (IsTypeScript(language) && selected.Contains("react", StringComparer.OrdinalIgnoreCase));
    }

    static bool IsTypeScript(string language) => string.Equals(language, "typescript", StringComparison.OrdinalIgnoreCase);

    static string? LanguageOf(string relative)
    {
        var segments = relative.Split('/');
        if (segments.Length != 4 || segments[0] != "skills" || segments[2] != ReferencesFolder) return null;

        var file = segments[3];
        if (!file.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return null;

        var name = file[..^Extension.Length];
        var separator = name.IndexOf('-');
        var candidate = separator < 0 ? name : name[..separator];
        return AiRuleLanguages.IsLanguage(candidate) ? candidate : null;
    }
}
