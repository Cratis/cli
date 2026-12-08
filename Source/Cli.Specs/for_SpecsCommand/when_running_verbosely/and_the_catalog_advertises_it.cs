// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_SpecsCommand.when_running_verbosely;

public class and_the_catalog_advertises_it : given.a_model_with_specifications
{
    given.a_recording_screenplay_runner _runner;
    SpecificationRun _run;

    void Establish() => _runner = new(advertisesVerbose: true);

    void Because() => _run = SpecificationRun.Of(_root, null, true, _runner, CancellationToken.None);

    [Fact] void should_run_the_specifications() => _run.Report.Executed.ShouldEqual(3);
    [Fact] void should_send_verbose_true() => _runner.RunPages.Single()["verbose"]!.GetValue<bool>().ShouldBeTrue();
}
