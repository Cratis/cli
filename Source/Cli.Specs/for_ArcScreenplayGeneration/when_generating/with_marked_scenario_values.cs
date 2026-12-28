// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay;
using Cratis.Cli.for_ArcScreenplayGeneration.given;

namespace Cratis.Cli.for_ArcScreenplayGeneration.when_generating;

public class with_marked_scenario_values : Specification
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(MarkedScenarioValues.Keep, true)]
    [InlineData(MarkedScenarioValues.LeaveOut, false)]
    public void should_generate_a_document_with_the_selected_policy(MarkedScenarioValues? policy, bool includesMarkedValue)
    {
        var generated = ArcScreenplayGeneration.GenerateFrom(
            AnApplicationWithAMarkedScenario.Load(),
            "Library.csproj",
            ScreenplayGenerationOptions.Default with { MarkedScenarioValues = policy });

        generated.Source.ShouldContain("command RegisterProject");
        generated.Source.Contains(AnApplicationWithAMarkedScenario.MarkedValue, StringComparison.Ordinal).ShouldEqual(includesMarkedValue);
    }
}
