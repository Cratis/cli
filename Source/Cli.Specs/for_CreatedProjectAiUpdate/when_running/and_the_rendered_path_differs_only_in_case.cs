// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_rendered_path_differs_only_in_case : given.a_repository_with_an_ai_install
{
    CreatedProjectAiUpdateResult _result = null!;

    void Because() => _result = CreatedProjectAiUpdate.Run(_app, new HashSet<string> { Path.Combine(_app, ".CRATIS", "ai.json") }, []);

    [Fact] void should_not_treat_it_as_the_ai_configuration() => _result.Status.ShouldEqual("skipped");
    [Fact] void should_not_delete_the_lower_case_file() => File.Exists(_rendered).ShouldBeTrue();
}
