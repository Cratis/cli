// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_template_rendered_no_configuration : given.a_repository_with_an_ai_install
{
    CreatedProjectAiUpdateResult _result = null!;
    string _before = null!;

    void Establish() => _before = File.ReadAllText(_rendered);

    void Because() => _result = CreatedProjectAiUpdate.Run(_app, new HashSet<string>(), []);

    [Fact] void should_skip() => _result.Status.ShouldEqual("skipped");
    [Fact] void should_not_delete_the_existing_file() => File.ReadAllText(_rendered).ShouldEqual(_before);
    [Fact] void should_not_synchronize_a_corpus_here() => Directory.Exists(Path.Combine(_app, ".cratis", "ai")).ShouldBeFalse();
}
