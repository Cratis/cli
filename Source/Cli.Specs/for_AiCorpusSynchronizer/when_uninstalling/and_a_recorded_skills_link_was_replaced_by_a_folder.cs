// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_uninstalling;

public class and_a_recorded_skills_link_was_replaced_by_a_folder : given.an_ownership_plan
{
    string _path = null!;

    void Establish()
    {
        _path = Path.Combine(_project, ".pi", "skills");
        DeleteLink(_path);
        Directory.CreateDirectory(_path);
        File.WriteAllText(Path.Combine(_path, "user.txt"), "keep");
    }

    void Because() => _result = AiCorpusSynchronizer.Uninstall(_project, force: true);

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_folder_and_its_file() => File.ReadAllText(Path.Combine(_path, "user.txt")).ShouldEqual("keep");
    [Fact] void should_warn_that_the_folder_is_released() => _result.Warnings.ShouldContain(warning => warning.Contains("'.pi/skills'", StringComparison.Ordinal));
}
