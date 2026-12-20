// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public partial class a_corpus_with_skill_credits : a_project_with_repository_skills
{
    protected const string ReviewLicense = "MIT License\r\n\r\nCopyright (c) Vendor   \r\n";
    protected const string ReviewProvenance = "# Provenance\r\n\r\n    Adapted with permission from Martin Dilger and Nebulit GmbH.  ";
    protected const string AuditProvenance = "Material from another author.\n";
    protected const string CorpusLicense = "MIT License\n\nCopyright (c) Cratis\n";
    protected const string ExampleLicense = "MIT License  \r\n\r\nCopyright (c) Cratis\t\r\n";

    protected string Notices => Absolute(".cratis/ai/THIRD-PARTY-NOTICES.md");

    void Establish()
    {
        File.WriteAllText(Path.Combine(_corpus, "LICENSE"), CorpusLicense);
        WriteSkillFile("example/LICENSE", ExampleLicense);
        WriteSkillFile("audit/SKILL.md", "# Audit");
        WriteSkillFile("audit/LICENSE", CorpusLicense);
        WriteSkillFile("audit/references/provenance.md", AuditProvenance);
        WriteSkillFile("review/LICENSE", ReviewLicense);
        WriteSkillFile("review/references/provenance.md", ReviewProvenance);
        var catalog = Path.Combine(_corpus, ".cratis", "ai", "profile-catalog.json");
        File.WriteAllText(catalog, File.ReadAllText(catalog).Replace("\"example\",\"review\"", "\"review\",\"example\",\"audit\"", StringComparison.Ordinal));
    }

    protected (string Skill, string[] Credits)[] ReadNoticeSections() =>
        [.. NoticeSections.Matches(Encoding.UTF8.GetString(File.ReadAllBytes(Notices)))
            .Select(section => (section.Groups["skill"].Value, section.Groups["credit"].Captures.Select(credit => credit.Value).ToArray()))];

    protected AiInstallationManifest ReadManifest() => JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestFile))!;

    protected void RetireSkills(params string[] names)
    {
        foreach (var name in names) Directory.Delete(CorpusSkillPath(name), recursive: true);
    }

    string CorpusSkillPath(string relative) => Path.Combine(_corpus, ".cratis", "ai", "skills", relative);

    protected void WriteSkillFile(string relative, string text, string skillRoot = "skills")
    {
        var path = Path.Combine(_corpus, ".cratis", "ai", skillRoot, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    // Consume each whole fenced block, including any headings and shorter fences in the credit.
    [GeneratedRegex(@"^## (?<skill>[^\r\n]+)\n(?:\n(?<fence>`{3,})\n(?<credit>[\s\S]*?)\n\k<fence>`*\n)*", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NoticeSections { get; }
}
