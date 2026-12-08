// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_project_root_already_has_an_install : given.a_repository_with_an_ai_install
{
    CreatedProjectAiUpdateResult _result = null!;

    void Because() => _result = CreatedProjectAiUpdate.Run(_repository, new HashSet<string>(), [".cratis/ai.json"]);

    [Fact] void should_use_the_existing_install() => _result.Outcome.ShouldEqual("using-existing-install");
    [Fact] void should_run_no_sync() => _result.Actions.ShouldBeEmpty();
    [Fact] void should_keep_the_configuration() => File.ReadAllText(Path.Combine(_repository, ".cratis", "ai.json")).ShouldContain("\"cratis/documentation\"");
    [Fact] void should_install_no_corpus() => Directory.Exists(Path.Combine(_repository, ".cratis", "ai")).ShouldBeFalse();
}
