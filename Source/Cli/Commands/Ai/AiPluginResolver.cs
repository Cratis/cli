// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Resolves skills from verified plugin checkouts without following links.</summary>
internal static class AiPluginResolver
{
    /// <summary>The prefix of the source recorded for every installed plugin file.</summary>
    internal const string SourcePrefix = "plugins/";

    static readonly string[] _otherForms = ["agents", "commands", "hooks", "prompts"];

    internal static AiPluginSelection Resolve(string corpusPath, IReadOnlyList<(AiPluginReference Plugin, AiCorpus Checkout)> plugins, List<string> warnings)
    {
        if (plugins.Count == 0) return new([], []);

        var corpusSkills = Path.Combine(corpusPath, ".cratis", "ai", "skills");
        var reserved = new HashSet<string>(Directory.Exists(corpusSkills) ? Directory.EnumerateDirectories(corpusSkills).Select(path => Path.GetFileName(path)) : [], StringComparer.OrdinalIgnoreCase);
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<AiCorpusAsset> assets = [];
        List<AiInstalledPlugin> installed = [];
        foreach (var (plugin, checkout) in plugins)
        {
            var checkoutLinks = AiPluginSource.CheckoutLinks(checkout.Path, plugin);
            var root = FindRoot(checkout.Path, plugin, warnings, checkoutLinks);
            var skills = root is null ? [] : FindSkills(root, plugin, warnings, checkoutLinks).ToArray();
            ReportMissingSkills(plugin, skills, warnings);

            List<string> selected = [];
            foreach (var skill in skills)
            {
                if (!SelectSkill(plugin, skill.Name, reserved, claimed, warnings)) continue;
                AddAssets(skill, $"skills/{skill.Name}", plugin, warnings, assets, checkoutLinks);
                selected.Add(skill.Name);
            }
            installed.Add(new(plugin.Name, plugin.Source, plugin.Ref, AiCorpusSynchronizer.Revision(checkout.Path), [.. selected.Order(StringComparer.Ordinal)])
            {
                RefKind = AiPluginTags.ResolveKind(plugin, checkout.Path)
            });
        }
        return new([.. assets], [.. installed]);
    }

    static DirectoryInfo? FindRoot(string checkout, AiPluginReference plugin, List<string> warnings, HashSet<string> checkoutLinks)
    {
        var root = new DirectoryInfo(checkout);
        foreach (var segment in (plugin.Path ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            root = new(Path.Combine(root.FullName, segment));
            if (!CanRead(root, Path.GetRelativePath(checkout, root.FullName), plugin, warnings, checkoutLinks)) return null;
        }
        return root;
    }

    static IEnumerable<DirectoryInfo> FindSkills(DirectoryInfo root, AiPluginReference plugin, List<string> warnings, HashSet<string> checkoutLinks)
    {
        ReportOtherForms(root, plugin, warnings);
        var skills = new DirectoryInfo(Path.Combine(root.FullName, "skills"));
        if (!CanRead(skills, "skills", plugin, warnings) || !skills.Exists) yield break;
        foreach (var skill in skills.EnumerateDirectories().OrderBy(entry => entry.Name, StringComparer.Ordinal))
        {
            var directory = $"skills/{skill.Name}";
            if (!CanRead(skill, directory, plugin, warnings)) continue;
            if (plugin.Skills?.Contains(skill.Name, StringComparer.Ordinal) == false) continue;
            var definition = new FileInfo(Path.Combine(skill.FullName, "SKILL.md"));
            if (CanRead(definition, $"{directory}/SKILL.md", plugin, warnings, checkoutLinks) && definition.Exists) yield return skill;
        }
    }

    static void ReportOtherForms(DirectoryInfo root, AiPluginReference plugin, List<string> warnings)
    {
        var forms = _otherForms.Where(name => new DirectoryInfo(Path.Combine(root.FullName, name)) is { Exists: true } entry && !AiPluginSource.IsLink(entry)).ToList();
        if (new FileInfo(Path.Combine(root.FullName, ".mcp.json")) is { Exists: true } mcp && !AiPluginSource.IsLink(mcp)) forms.Add(".mcp.json");
        if (forms.Count != 0) warnings.Add($"Plugin '{plugin.Name}' also ships {string.Join(", ", forms)}; cratis ai installs only its skills.");
    }

    static void ReportMissingSkills(AiPluginReference plugin, DirectoryInfo[] skills, List<string> warnings)
    {
        var found = skills.Select(skill => skill.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var name in (plugin.Skills ?? []).Except(found, StringComparer.Ordinal)) warnings.Add($"Plugin '{plugin.Name}' does not ship skill '{name}'.");
        if (skills.Length == 0) warnings.Add($"Plugin '{plugin.Name}' ships no skills.");
    }

    static bool SelectSkill(AiPluginReference plugin, string name, HashSet<string> reserved, HashSet<string> claimed, List<string> warnings)
    {
        if (reserved.Contains(name))
        {
            warnings.Add($"Plugin '{plugin.Name}' skill '{name}' has the name of a Cratis skill; the Cratis skill is kept.");
            return false;
        }
        if (claimed.Add(name)) return true;
        warnings.Add($"Plugin '{plugin.Name}' skill '{name}' has the name of an earlier plugin skill; the first skill is kept.");
        return false;
    }

    static void AddAssets(DirectoryInfo directory, string relative, AiPluginReference plugin, List<string> warnings, List<AiCorpusAsset> assets, HashSet<string> checkoutLinks)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos().OrderBy(entry => entry.Name, StringComparer.Ordinal))
        {
            var destination = $"{relative}/{entry.Name}";
            if (entry is DirectoryInfo && AiCorpusResolver.IsVerificationAsset($"{destination}/")) continue;
            if (!CanRead(entry, destination, plugin, warnings, checkoutLinks) || AiCorpusResolver.IsVerificationAsset(destination)) continue;
            if (entry is DirectoryInfo subdirectory)
            {
                AddAssets(subdirectory, destination, plugin, warnings, assets, checkoutLinks);
            }
            else
            {
                AiOwnershipPlan.Canonical(destination);
                assets.Add(new(entry.FullName, destination, $"{SourcePrefix}{plugin.Name}/{destination}") { Vendored = true });
            }
        }
    }

    static bool CanRead(FileSystemInfo entry, string relative, AiPluginReference plugin, List<string> warnings, HashSet<string>? checkoutLinks = null)
    {
        if (string.Equals(entry.Name, ".git", StringComparison.OrdinalIgnoreCase)) return false;
        if (!AiPluginSource.IsLink(entry) && checkoutLinks?.Contains(entry.FullName) != true) return true;
        warnings.Add($"Plugin '{plugin.Name}' links '{relative}'; links are not installed.");
        return false;
    }
}

/// <summary>Third-party skill assets and their manifest metadata.</summary>
/// <param name="Assets">The selected skill files.</param>
/// <param name="Installed">The resolved plugins and installed skill names.</param>
internal sealed record AiPluginSelection(AiCorpusAsset[] Assets, AiInstalledPlugin[] Installed);
