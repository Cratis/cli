// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_running_specifications;

public class and_there_are_more_than_one_page_of_them : given.a_model_with_specifications
{
    /// <summary>
    /// One more than the largest page the reference evaluator's result set returns, so the run has to ask for a
    /// second page and a truncated report cannot pass.
    /// </summary>
    const int Count = 201;

    CommandOutcome _outcome;

    void Establish()
    {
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

    async Task Because() => _outcome = await Run("specs", "--format", "json");

    [Fact] void should_pass_the_run() => _outcome.ExitCode.ShouldEqual(0);
    [Fact] void should_discover_every_specification() => _outcome.Report.GetProperty("discovered").GetInt32().ShouldEqual(Count);
    [Fact] void should_execute_every_specification() => _outcome.Report.GetProperty("executed").GetInt32().ShouldEqual(Count);
    [Fact] void should_report_a_row_for_every_specification() => _outcome.Report.GetProperty("results").GetArrayLength().ShouldEqual(Count);
    [Fact] void should_report_each_specification_once() => Addresses().Distinct(StringComparer.Ordinal).Count().ShouldEqual(Count);

    string[] Addresses() =>
        [.. _outcome.Report.GetProperty("results").EnumerateArray().Select(result => result.GetProperty("address").GetString()!)];
}
