// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class with_a_marked_scenario_values_option : given.a_generate_screenplay_command
{
    [Theory]
    [InlineData("leave-out", MarkedScenarioValues.LeaveOut)]
    [InlineData("keep", MarkedScenarioValues.Keep)]
    [InlineData(null, null)]
    public async Task should_forward_the_selected_policy_without_overriding_the_default(string? value, MarkedScenarioValues? expected)
    {
        _settings.MarkedScenarioValues = value;

        _settings.Validate().Successful.ShouldBeTrue();
        await Execute();

        await _generation.Received(1).Generate(
            Arg.Any<string>(),
            Arg.Is<ScreenplayGenerationOptions>(options => options.MarkedScenarioValues == expected),
            Arg.Any<Action<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void should_reject_an_unknown_policy_and_list_the_choices()
    {
        _settings.MarkedScenarioValues = "redact";

        var validation = _settings.Validate();

        validation.Successful.ShouldBeFalse();
        validation.Message.ShouldContain("leave-out");
        validation.Message.ShouldContain("keep");
    }
}
