// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_SpecsCommand.when_running_verbosely;

public class and_the_embedded_server_advertises_it : given.a_model_with_specifications
{
    SpecificationRun _run;

    void Because() => _run = SpecificationRun.Of(_root, null, true, new ScreenplayMcpRunner(), CancellationToken.None);

    [Fact] void should_run_the_specifications() => _run.Report.Executed.ShouldEqual(3);
    [Fact] void should_pass_them() => _run.Report.Passed.ShouldEqual(3);
}
