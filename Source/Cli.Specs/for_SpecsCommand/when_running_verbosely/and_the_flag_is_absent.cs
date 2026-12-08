// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_SpecsCommand.when_running_verbosely;

public class and_the_flag_is_absent : given.a_model_with_specifications
{
    given.a_recording_screenplay_runner _runner;
    SpecificationRun _run;

    void Establish() => _runner = new(advertisesVerbose: true);

    void Because() => _run = SpecificationRun.Of(_root, null, false, _runner, CancellationToken.None);

    [Fact] void should_run_the_specifications() => _run.Report.Executed.ShouldEqual(3);
    [Fact] void should_send_no_verbose_parameter() => _runner.RunPages.Any(page => page.ContainsKey("verbose")).ShouldBeFalse();
    [Fact] void should_send_only_the_paging_arguments() => _runner.RunPages.Single().Select(argument => argument.Key).ShouldEqual(["offset", "limit"]);
    [Fact] void should_not_ask_for_the_catalog() => _runner.Requests.Exists(request => request["method"]!.GetValue<string>() == "tools/list").ShouldBeFalse();
}
