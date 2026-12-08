// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_only_customizations_were_added : given.a_customized_application
{
    ArtifactPublicationResult _result = null!;

    async Task Establish()
    {
        Edit("Customizations/Program.cs", "// services");
        Edit("Customizations/styles.css", ":root { --cratis-x: 1; }");
        Edit("appsettings.Development.json", "{}");
        ChangeModel();
        await Task.CompletedTask;
    }

    async Task Because() => _result = await Publish(false);

    [Fact] void should_write_the_model_change() => _result.Written.ShouldBeGreaterThan(0);
    [Fact] void should_report_the_customizations_as_untouched() => _result.Receipt.Untouched.ShouldContainOnly(["Customizations/", "appsettings.Development.json"]);
    [Fact] void should_keep_the_customization_bytes() => (File.ReadAllText(PathOf("Customizations/Program.cs")) + File.ReadAllText(PathOf("Customizations/styles.css")) + File.ReadAllText(PathOf("appsettings.Development.json"))).ShouldEqual("// services:root { --cratis-x: 1; }{}");
}
