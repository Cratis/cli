// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_SpecsCommand.when_running_verbosely;

public class and_the_catalog_does_not_advertise_it : given.a_model_with_specifications
{
    given.a_recording_screenplay_runner _runner;
    Exception _error;

    void Establish() => _runner = new(advertisesVerbose: false);

    void Because() => _error = Catch.Exception(() => SpecificationRun.Of(_root, null, true, _runner, CancellationToken.None));

    [Fact] void should_refuse_the_run_as_a_read_refusal() => _error.ShouldBeOfExactType<ScreenplayModelReadRefused>();
    [Fact] void should_tell_the_user_to_upgrade() => _error.Message.ShouldContain("Upgrade the CLI");
    [Fact] void should_not_run_any_specification() => _runner.RunPages.ShouldBeEmpty();
}
