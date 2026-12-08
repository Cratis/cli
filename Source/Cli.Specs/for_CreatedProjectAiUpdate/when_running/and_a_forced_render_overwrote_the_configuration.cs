// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_a_forced_render_overwrote_the_configuration : given.a_repository_with_an_ai_install
{
    CreatedProjectAiUpdateResult _result = null!;

    void Because() => _result = CreatedProjectAiUpdate.Run(_app, new HashSet<string> { _rendered }, [], new HashSet<string> { _rendered });

    [Fact] void should_use_the_enclosing_install() => _result.Outcome.ShouldEqual("using-enclosing-install");
    [Fact] void should_keep_the_overwritten_file() => File.Exists(_rendered).ShouldBeTrue();
}
