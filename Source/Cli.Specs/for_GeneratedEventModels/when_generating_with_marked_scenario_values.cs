// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay;
using Cratis.Arc.Screenplay.Embedded.Hosting.Catalog;
using Cratis.Cli.for_ArcScreenplayGeneration.given;

namespace Cratis.Cli.for_GeneratedEventModels;

public class when_generating_with_marked_scenario_values : Specification
{
    [Theory]
    [InlineData(null, null, false, true)]
    [InlineData("keep", MarkedScenarioValues.Keep, false, true)]
    [InlineData("leave-out", MarkedScenarioValues.LeaveOut, false, false)]
    [InlineData(null, null, true, false)]
    [InlineData("keep", MarkedScenarioValues.Keep, true, true)]
    [InlineData("leave-out", MarkedScenarioValues.LeaveOut, true, false)]
    public void should_generate_documents_with_the_selected_policy(string? value, MarkedScenarioValues? expected, bool useUuid, bool includesMarkedValue)
    {
        var settings = new ViewSettings { MarkedScenarioValues = value };
        settings.Validate().Successful.ShouldBeTrue();
        settings.MarkedValues.ShouldEqual(expected);

        var output = new ProjectOutput(AnApplicationWithAMarkedScenario.Name, AnApplicationWithAMarkedScenario.Name, "net11.0", "Library.dll");
        var (resources, _) = GeneratedEventModels.GenerateFrom(AnApplicationWithAMarkedScenario.Load(useUuid), output, settings.MarkedValues);

        var catalog = EventModelCatalog.For([resources!]);
        var project = catalog.Projects.Single();
        project.Documents.ShouldNotBeEmpty();
        var markedValue = useUuid ? AnApplicationWithAMarkedScenario.MarkedUuid : AnApplicationWithAMarkedScenario.MarkedValue;
        var statesMarkedValue = project.Documents.Any(document =>
            catalog.TryGetSource(project.Id, document.Id, out var source) &&
            source.Contains(markedValue, StringComparison.OrdinalIgnoreCase));
        statesMarkedValue.ShouldEqual(includesMarkedValue);
    }

    [Fact]
    public void should_reject_an_unknown_policy_and_list_the_choices()
    {
        var validation = new ViewSettings { MarkedScenarioValues = "redact" }.Validate();

        validation.Successful.ShouldBeFalse();
        validation.Message.ShouldContain("leave-out");
        validation.Message.ShouldContain("keep");
    }
}
