// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand;

public class when_the_model_is_outside_the_working_directory : given.a_model_with_specifications
{
    CommandOutcome _inside;
    CommandOutcome[] _outside;

    async Task Because()
    {
        var parent = Path.GetDirectoryName(_root)!;
        _inside = await Run("specs", "--format", "json");
        _outside = await Task.WhenAll(
            new[] { $"./{Path.GetFileName(_root)}", _root, _modelFile }
                .Select(target => RunFrom(parent, "specs", target, "--format", "json")));
    }

    [Fact]
    void should_report_the_same_outcome_and_counts_for_each_path()
    {
        _inside.ExitCode.ShouldEqual(0);
        var inside = _inside.Report;
        foreach (var result in _outside)
        {
            result.ExitCode.ShouldEqual(0);
            var outside = result.Report;
            foreach (var property in new[] { "outcome", "discovered", "selected", "executed", "passed", "failed", "unsupported" })
            {
                outside.GetProperty(property).GetRawText().ShouldEqual(inside.GetProperty(property).GetRawText());
            }
        }
    }
}
