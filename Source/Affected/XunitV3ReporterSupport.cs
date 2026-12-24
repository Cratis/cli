// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected;

internal static class XunitV3ReporterSupport
{
    internal static bool OffersJsonReporter(IReadOnlyList<string> help)
    {
        var section = help.SkipWhile(line => !line.TrimStart().StartsWith("-reporter <option>", StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(line => line.Length == 0 || char.IsWhiteSpace(line[0]))
            .Select(line => line.TrimStart())
            .ToArray();
        var reporters = section.Where(line => line.StartsWith(':')).Select(line => line[1..].TrimStart()).ToArray();
        var json = reporters.Where(line => HasSwitch(line, "json")).ToArray();
        return json.Length == 1
            && json[0].Contains("show full progress messages in JSON", StringComparison.Ordinal)
            && !reporters.Any(line => HasSwitch(line, "default") && !line.Contains("show standard progress messages", StringComparison.Ordinal))
            && !section.Any(line => line.StartsWith("* ", StringComparison.Ordinal) && IsAutomaticReporterInUse(line));
    }

    static bool HasSwitch(string line, string name) => line.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase);

    static bool IsAutomaticReporterInUse(string line) => line[2..] switch
    {
        "AppVeyor CI support" => HasEnvironment("APPVEYOR_API_URL"),
        "Azure DevOps/VSTS CI support" => HasEnvironment("VSTS_ACCESS_TOKEN", "SYSTEM_TEAMFOUNDATIONCOLLECTIONURI", "SYSTEM_TEAMPROJECT", "BUILD_BUILDID"),
        "TeamCity CI support" => HasEnvironment("TEAMCITY_PROJECT_NAME"),

        // The help does not reveal when a project's own automatic reporter will be selected.
        _ => true
    };

    static bool HasEnvironment(params string[] names) => names.All(name => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)));
}
