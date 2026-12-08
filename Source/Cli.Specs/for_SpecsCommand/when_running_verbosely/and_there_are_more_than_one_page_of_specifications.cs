// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_SpecsCommand.when_running_verbosely;

public class and_there_are_more_than_one_page_of_specifications : given.a_model_with_specifications
{
    /// <summary>
    /// One more than the largest page the evaluator returns, so the run has to continue onto a second page.
    /// </summary>
    const int Count = 201;

    given.a_recording_screenplay_runner _runner;
    SpecificationRun _run;

    void Establish()
    {
        _runner = new(advertisesVerbose: true);
        List<string> lines =
        [
            "concept ProjectCode : String",
            "module Projects",
            "  feature Registration",
            "    slice StateChange Register",
            "      command RegisterProject",
            "        code ProjectCode identifier",
            "        produces ProjectRegistered",
            "          for code",
            "          code = code",
            "      event ProjectRegistered",
            "        code ProjectCode"
        ];
        for (var index = 0; index < Count; index++)
        {
            lines.AddRange(
                $"      specification RegisteringProject{index:D3}",
                "        when RegisterProject",
                $"          code = \"code-{index:D3}\"",
                "        then ProjectRegistered",
                $"          code = \"code-{index:D3}\"");
        }

        _modelFile = Write("application.play", string.Join('\n', lines));
    }

    void Because() => _run = SpecificationRun.Of(_root, null, true, _runner, CancellationToken.None);

    [Fact] void should_report_every_specification() => _run.Report.Results.Length.ShouldEqual(Count);
    [Fact] void should_ask_for_more_than_one_page() => _runner.RunPages.ToArray().Length.ShouldBeGreaterThan(1);
    [Fact] void should_send_verbose_true_on_every_page() => _runner.RunPages.All(page => page["verbose"]?.GetValue<bool>() == true).ShouldBeTrue();
}
