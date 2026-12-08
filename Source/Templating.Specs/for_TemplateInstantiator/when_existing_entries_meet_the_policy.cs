// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable IDE0051 // Establish/Because are invoked by the Specification framework via reflection
#pragma warning disable RCS1213 // Establish/Because are invoked by the Specification framework via reflection

using Cratis.Templating.Specs.for_TemplateInstantiator.given;

namespace Cratis.Templating.Specs.for_TemplateInstantiator;

public class when_existing_entries_meet_the_policy : an_instantiator
{
    [Theory]
    [InlineData(true, false, false, "mine")]
    [InlineData(false, false, true, "mine")]
    [InlineData(false, true, false, "template readme")]
    public void should_apply_the_policy(bool admitted, bool force, bool throws, string expectedContent)
    {
        var root = CreateTemplate(r => File.WriteAllText(Path.Combine(r, "README.md"), "template readme"));
        var output = Path.Combine(Path.GetTempPath(), "cratis-templating-specs", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "README.md"), "mine");
        var error = Catch.Exception(() => new TemplateInstantiator().Instantiate(
            TemplateConfigParser.ParseFile(Path.Combine(root, ".template.config", "template.json")),
            root,
            new InstantiationInputs("MyApp", output, new Dictionary<string, string>(), Force: force, AdmitsExistingEntry: admitted ? (_, _) => true : null)));
        (error is not null, File.ReadAllText(Path.Combine(output, "README.md"))).ShouldEqual((throws, expectedContent));
    }
}
