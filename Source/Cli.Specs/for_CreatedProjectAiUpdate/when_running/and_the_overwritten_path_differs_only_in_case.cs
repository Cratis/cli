// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_overwritten_path_differs_only_in_case : given.a_repository_with_an_ai_install
{
    bool _caseInsensitive;

    void Establish() => _caseInsensitive = File.Exists(Path.Combine(_app, ".CRATIS", "ai.json"));

    void Because()
    {
        if (_caseInsensitive) CreatedProjectAiUpdate.Run(_app, new HashSet<string> { _rendered }, [], new HashSet<string> { Path.Combine(_app, ".CRATIS", "ai.json") });
    }

    [Fact]
    void should_treat_the_alias_as_the_overwritten_file()
    {
        if (_caseInsensitive) File.Exists(_rendered).ShouldBeTrue();
    }
}
