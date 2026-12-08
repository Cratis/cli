// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_an_ancestor_has_an_ai_install : given.a_repository_with_an_ai_install
{
    CreatedProjectAiUpdateResult _result = null!;
    string _enclosingBefore = null!;

    void Establish() => _enclosingBefore = File.ReadAllText(Path.Combine(_project, ".cratis", "ai.json"));

    void Because() => _result = CreatedProjectAiUpdate.Run(_app, new HashSet<string> { _rendered }, []);

    [Fact] void should_use_the_enclosing_install() => _result.Outcome.ShouldEqual("using-enclosing-install");
    [Fact] void should_name_the_ancestor_unambiguously() => _result.Detail.ShouldContain("the parent folder");
    [Fact] void should_list_the_missing_profile() => _result.MissingProfiles.ShouldContain("cratis/application");
    [Fact] void should_print_the_command_to_add_it_keeping_the_installed_harnesses() => _result.Detail.ShouldContain("cratis ai install --profiles cratis/example,cratis/application --harnesses pi");
    [Fact] void should_not_suggest_harnesses_the_user_never_chose() => _result.Detail.ShouldNotContain("claude");
    [Fact] void should_remove_the_rendered_configuration() => Directory.Exists(Path.Combine(_app, ".cratis")).ShouldBeFalse();
    [Fact] void should_not_install_a_corpus_here() => Directory.Exists(Path.Combine(_app, ".cratis", "ai")).ShouldBeFalse();
    [Fact] void should_not_edit_the_enclosing_configuration() => File.ReadAllText(Path.Combine(_project, ".cratis", "ai.json")).ShouldEqual(_enclosingBefore);
}
