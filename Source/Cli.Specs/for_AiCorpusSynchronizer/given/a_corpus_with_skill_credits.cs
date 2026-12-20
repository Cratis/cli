// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public class a_corpus_with_skill_credits : a_project_with_repository_skills
{
    protected const string ReviewLicense = "MIT License\r\n\r\nCopyright (c) Vendor   \r\n";
    protected const string ReviewProvenance = "# Provenance\r\n\r\n    Adapted with permission from Martin Dilger and Nebulit GmbH.  ";
    protected const string AuditProvenance = "Material from another author.\n";
    protected const string CorpusLicense = "MIT License\n\nCopyright (c) Cratis\n";

    protected string Notices => Absolute(".cratis/ai/THIRD-PARTY-NOTICES.md");

    void Establish()
    {
        File.WriteAllText(Path.Combine(_corpus, "LICENSE"), CorpusLicense);
        WriteSkillFile("example/LICENSE", "MIT License  \r\n\r\nCopyright (c) Cratis\t\r\n");
        WriteSkillFile("audit/SKILL.md", "# Audit");
        WriteSkillFile("audit/LICENSE", CorpusLicense);
        WriteSkillFile("audit/references/provenance.md", AuditProvenance);
        WriteSkillFile("review/LICENSE", ReviewLicense);
        WriteSkillFile("review/references/provenance.md", ReviewProvenance);
        var catalog = Path.Combine(_corpus, ".cratis", "ai", "profile-catalog.json");
        File.WriteAllText(catalog, File.ReadAllText(catalog).Replace("\"example\",\"review\"", "\"review\",\"example\",\"audit\"", StringComparison.Ordinal));
    }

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
}
