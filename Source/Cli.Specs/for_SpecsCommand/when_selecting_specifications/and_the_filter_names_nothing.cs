// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_selecting_specifications;

public class and_the_filter_names_nothing : given.a_model_with_specifications
{
    [Theory]
    [InlineData("Projects.Registration.Register.NoSuchSpecification")]
    [InlineData("sem1:0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData(SliceScope)]
    [InlineData("Projects")]
    [InlineData("projects.registration.register.registeringaproject")]
    public async Task should_refuse_the_selection_without_a_report(string filter)
    {
        var outcome = await Run("specs", "--filter", filter, "--format", "json");

        outcome.ExitCode.ShouldEqual(2);
        outcome.Text.ShouldBeEmpty();
        outcome.Error.ShouldContain("UnknownSpecificationSelection");
    }
}
