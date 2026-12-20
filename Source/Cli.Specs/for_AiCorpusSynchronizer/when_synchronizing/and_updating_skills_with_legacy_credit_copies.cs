// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_updating_skills_with_legacy_credit_copies : given.a_corpus_with_skill_credits
{
    const string UserLicense = "The repository owns this file.";
    string _notices = null!;

    void Establish()
    {
        InstallAll();
        var manifest = ReadManifest();
        var license = RecordLegacyFile("skills/audit/LICENSE", CorpusLicense);
        var provenance = RecordLegacyFile("skills/audit/references/provenance.md", AuditProvenance);
        File.WriteAllText(ManifestFile, JsonSerializer.Serialize(manifest with { Files = [.. manifest.Files, license, provenance] }));
        File.WriteAllText(Absolute(".cratis/ai/skills/example/LICENSE"), UserLicense);
        RetireSkills("review");
    }

    void Because()
    {
        _result = InstallAll();
        _notices = File.ReadAllText(Notices);
    }

    [Fact] void should_update_without_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_drop_the_retired_skills_credit() => _notices.Contains(ReviewProvenance, StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_keep_the_remaining_skills_credit() => _notices.ShouldContain(AuditProvenance);

    [Theory]
    [InlineData("LICENSE")]
    [InlineData("references/provenance.md")]
    void should_remove_old_managed_credit_files(string file) => File.Exists(Absolute($".cratis/ai/skills/audit/{file}")).ShouldBeFalse();

    [Fact] void should_prune_empty_references() => Directory.Exists(Absolute(".cratis/ai/skills/audit/references")).ShouldBeFalse();
    [Fact] void should_leave_unowned_credit_files_alone() => File.ReadAllText(Absolute(".cratis/ai/skills/example/LICENSE")).ShouldEqual(UserLicense);

    AiManagedFile RecordLegacyFile(string destination, string content)
    {
        var path = Absolute($".cratis/ai/{destination}");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return new(destination, destination, AiCorpusSynchronizer.Hash(File.ReadAllBytes(path)));
    }
}
