// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Resolves which corpus files a configuration installs.</summary>
static class AiCorpusResolver
{
    const string RulesRoot = "rules";
    const string SkillsRoot = "skills";
    const string HarnessesRoot = "harnesses";
    const string CatalogDestination = "profile-catalog.json";
    static readonly string _descriptorDestination = AiMcpDescriptor.RelativePath[(AiCorpusSynchronizer.ManagedRoot.Length + 1)..];
    static readonly string[] _managedRootFiles = [CatalogDestination, _descriptorDestination, AiThirdPartyNotices.Destination];
    static readonly string[] _categories = ["agents", "prompts", "hooks"];

    internal static IEnumerable<AiCorpusAsset> Resolve(string corpusPath, AiConfiguration configuration, List<string>? warnings = null)
    {
        var selected = AiCorpusProfiles.Selected(corpusPath, configuration);
        var catalogPath = Path.Combine(corpusPath, AiCorpusSynchronizer.ManagedRoot, CatalogDestination);
        using var catalog = JsonDocument.Parse(File.ReadAllText(catalogPath));
        var profiles = AiCorpusProfiles.CatalogProfiles(catalog);
        foreach (var asset in DescriptorAssets(corpusPath, catalogPath)) yield return asset;

        var skillNames = profiles.Where(profile => selected.Contains(profile.GetProperty("id").GetString()!))
            .SelectMany(AiCorpusProfiles.AvailableTargets)
            .ToHashSet(StringComparer.Ordinal);
        var corpusRoot = Path.Combine(corpusPath, AiCorpusSynchronizer.ManagedRoot);
        var rules = RuleAssets(corpusRoot, configuration, selected).ToArray();
        var agents = AiCorpusProfiles.AgentStems(corpusPath, configuration, warnings ?? []);
        var categories = CategoryAssets(corpusRoot).ToArray();
        if (agents is not null)
        {
            var present = categories.Where(asset => asset.Source.StartsWith("agents/", StringComparison.Ordinal)).Select(asset => AgentStem(asset.Source)).ToHashSet(StringComparer.Ordinal);
            foreach (var ghost in agents.Where(agent => !present.Contains(agent)).Order(StringComparer.Ordinal))
            {
                warnings?.Add($"Profile catalog names agent '{ghost}', which the corpus does not contain; skipped.");
            }
        }

        var assets = rules
            .Concat(categories.Where(asset => AgentAllowed(asset.Source, agents)))
            .Concat(SkillAssets(corpusRoot, skillNames, configuration))
            .Concat(HarnessAssets(corpusRoot, configuration, rules).Where(asset => AgentAllowed(asset.Source, agents)));
        foreach (var asset in assets) yield return asset;
    }

    /// <summary>Checks the install layout without requiring assets retired by the current corpus or selection to still exist.</summary>
    /// <param name="destination">The canonical path relative to the managed root.</param>
    /// <returns>Whether the layout permits a corpus asset at that path.</returns>
    internal static bool CanInstallDestination(string destination)
    {
        var separator = destination.IndexOf('/');
        if (separator < 0) return _managedRootFiles.Contains(destination, StringComparer.Ordinal);

        var root = destination[..separator];
        if (root == RulesRoot || _categories.Contains(root, StringComparer.Ordinal)) return true;
        if (destination.IndexOf('/', separator + 1) < 0) return false;
        return root == HarnessesRoot || (root == SkillsRoot && !IsVerificationAsset(destination));
    }

    internal static bool IsVerificationAsset(string relative) =>
        relative.EndsWith("/verification.json", StringComparison.Ordinal) || relative.Contains("/evals/", StringComparison.Ordinal);

    static IEnumerable<AiCorpusAsset> DescriptorAssets(string corpusPath, string catalogPath)
    {
        var descriptor = AiProjectPaths.Within(AiProjectPaths.PhysicalRoot(corpusPath), AiMcpDescriptor.RelativePath);
        if (!File.Exists(descriptor)) yield break;
        yield return new(descriptor, _descriptorDestination, _descriptorDestination);
        yield return new(catalogPath, CatalogDestination, CatalogDestination);
    }

    static IEnumerable<AiCorpusAsset> RuleAssets(string corpusRoot, AiConfiguration configuration, HashSet<string> selected) =>
        AssetsUnder(corpusRoot, RulesRoot).Where(rule => RuleMatchesConfiguration(rule.Path!, configuration, selected));

    static string AgentStem(string source)
    {
        var name = Path.GetFileName(source);
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? name : name[..dot];
    }

    static bool AgentAllowed(string source, HashSet<string>? agents)
    {
        if (agents is null) return true;
        var parts = source.Split('/');
        var isAgent = parts[0] == "agents" || (parts[0] == HarnessesRoot && parts.Length > 3 && parts[2] == "agents");
        return !isAgent || agents.Contains(AgentStem(source));
    }

    static IEnumerable<AiCorpusAsset> CategoryAssets(string corpusRoot) =>
        _categories.SelectMany(category => AssetsUnder(corpusRoot, category));

    static IEnumerable<AiCorpusAsset> SkillAssets(string corpusRoot, IEnumerable<string> skillNames, AiConfiguration configuration) =>
        skillNames.SelectMany(skill => AssetsUnder(corpusRoot, $"{SkillsRoot}/{skill}", excludeVerification: true))
            .Where(asset => AiSkillReferenceLanguages.Allows(asset.Source, configuration.Languages));

    static IEnumerable<AiCorpusAsset> HarnessAssets(string corpusRoot, AiConfiguration configuration, IEnumerable<AiCorpusAsset> rules)
    {
        var selectedRules = rules.Select(rule => rule.Source).ToHashSet(StringComparer.Ordinal);
        return configuration.Harnesses.SelectMany(harness => AssetsUnder(corpusRoot, $"{HarnessesRoot}/{harness}"))
            .Where(asset => HasSelectedRuleIfCopilotCopy(asset.Source, selectedRules));
    }

    static bool HasSelectedRuleIfCopilotCopy(string source, HashSet<string> selectedRules)
    {
        const string prefix = $"{HarnessesRoot}/copilot/instructions/";
        const string suffix = ".instructions.md";
        if (!source.StartsWith(prefix, StringComparison.Ordinal) || !source.EndsWith(suffix, StringComparison.Ordinal)) return true;

        var rule = source[prefix.Length..^suffix.Length];
        return selectedRules.Contains($"{RulesRoot}/{rule}.md");
    }

    static IEnumerable<AiCorpusAsset> AssetsUnder(string corpusRoot, string relativeRoot, bool excludeVerification = false)
    {
        var root = Path.Combine(corpusRoot, relativeRoot.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(root)) yield break;
        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(corpusRoot, path).Replace('\\', '/');
            if (excludeVerification && IsVerificationAsset(relative)) continue;
            yield return new(path, relative, relative);
        }
    }

    static bool RuleMatchesConfiguration(string path, AiConfiguration configuration, HashSet<string> selectedProfiles)
    {
        var content = File.ReadAllText(path);
        var frontmatterEnd = content.StartsWith("---\n", StringComparison.Ordinal) ? content.IndexOf("\n---\n", 4, StringComparison.Ordinal) : -1;
        var frontmatter = frontmatterEnd < 0 ? string.Empty : content[4..frontmatterEnd];
        if (!ProfileAllowsRule(FrontmatterValue(frontmatter, "profile"), configuration, selectedProfiles)) return false;

        return LanguageAllowsRule(path, FrontmatterValue(frontmatter, "applyTo") ?? string.Empty, configuration, selectedProfiles);
    }

    static bool ProfileAllowsRule(string? profile, AiConfiguration configuration, HashSet<string> selectedProfiles)
    {
        if (string.Equals(profile, "application", StringComparison.OrdinalIgnoreCase)) return HasSelectedProfile(selectedProfiles, "cratis/application");
        if (string.Equals(profile, "framework", StringComparison.OrdinalIgnoreCase)) return HasSelectedProfile(selectedProfiles, "cratis/engineering");
        if (profile?.StartsWith("cratis/", StringComparison.Ordinal) is not true) return true;

        return configuration.Profiles.Any(candidate => candidate == profile || candidate.StartsWith($"{profile}/", StringComparison.Ordinal));
    }

    static bool HasSelectedProfile(HashSet<string> selectedProfiles, string prefix) =>
        selectedProfiles.Any(candidate => candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    static bool LanguageAllowsRule(string path, string applyTo, AiConfiguration configuration, HashSet<string> selectedProfiles)
    {
        var applicability = AiRuleLanguages.Classify(applyTo);
        var languages = applicability.Languages;
        if (string.Equals(Path.GetFileName(path), "rtk.md", StringComparison.OrdinalIgnoreCase)) languages = new HashSet<string>(languages) { "typescript" };
        else if (applicability.Universal) return true;

        var hasDocumentation = applicability.Documentation && selectedProfiles.Contains("cratis/documentation");
        return hasDocumentation || languages.Any(language => configuration.Languages.Contains(language, StringComparer.OrdinalIgnoreCase));
    }

    static string? FrontmatterValue(string frontmatter, string name)
    {
        var prefix = $"{name}:";
        var line = frontmatter.Split('\n').FirstOrDefault(candidate => candidate.StartsWith(prefix, StringComparison.Ordinal));
        return line?[prefix.Length..].Trim().Trim('"');
    }
}
