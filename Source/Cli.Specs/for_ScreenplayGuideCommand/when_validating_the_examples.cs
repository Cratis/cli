// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_ScreenplayGuideCommand;

public class when_validating_the_examples : given.the_guide
{
    readonly List<string> _failures = [];
    int _examples;

    async Task Because()
    {
        foreach (var fence in Complete)
        {
            _examples++;
            var codes = await Validate(fence.Body);
            if (codes.Length > 0 || !_summary.GetProperty("valid").GetBoolean() || _summary.GetProperty("targetAdmission").GetProperty("status").GetString() != "passed")
            {
                _failures.Add($"validation: [{string.Join(", ", codes)}] in\n{fence.Body}");
                continue;
            }

            var run = SpecificationRun.Of(Path.GetDirectoryName(_document)!, null, CancellationToken.None).Report;
            if (run.Discovered == 0 || run.Failed != 0 || run.Unsupported != 0 || run.Passed != run.Discovered)
            {
                _failures.Add($"specifications: {run.Discovered} discovered, {run.Passed} passed, {run.Failed} failed, {run.Unsupported} unsupported");
            }
        }
    }

    [Fact] void should_have_a_complete_example() => _examples.ShouldBeGreaterThan(0);
    [Fact] void should_validate_clean_bind_and_pass_admission_with_every_specification_passing() => _failures.ShouldBeEmpty();
}
