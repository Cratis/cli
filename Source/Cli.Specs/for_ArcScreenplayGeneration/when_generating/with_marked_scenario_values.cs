// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay;
using Cratis.Cli.for_ArcScreenplayGeneration.given;

namespace Cratis.Cli.for_ArcScreenplayGeneration.when_generating;

public class with_marked_scenario_values : Specification
{
    [Theory]
    [InlineData(null, false, true)]
    [InlineData(MarkedScenarioValues.Keep, false, true)]
    [InlineData(MarkedScenarioValues.LeaveOut, false, false)]
    [InlineData(null, true, false)]
    [InlineData(MarkedScenarioValues.Keep, true, true)]
    [InlineData(MarkedScenarioValues.LeaveOut, true, false)]
    public void should_generate_a_document_with_the_selected_policy(MarkedScenarioValues? policy, bool useUuid, bool includesMarkedValue)
    {
        var generated = ArcScreenplayGeneration.GenerateFrom(
            AnApplicationWithAMarkedScenario.Load(useUuid),
            "Library.csproj",
            ScreenplayGenerationOptions.Default with { MarkedScenarioValues = policy });

        generated.Source.ShouldContain("command RegisterProject");
        var markedValue = useUuid ? AnApplicationWithAMarkedScenario.MarkedUuid : AnApplicationWithAMarkedScenario.MarkedValue;
        generated.Source.Contains(markedValue, StringComparison.OrdinalIgnoreCase).ShouldEqual(includesMarkedValue);
    }
}
