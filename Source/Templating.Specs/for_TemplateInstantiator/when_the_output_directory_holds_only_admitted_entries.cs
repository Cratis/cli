// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable IDE0051 // Establish/Because are invoked by the Specification framework via reflection
#pragma warning disable RCS1213 // Establish/Because are invoked by the Specification framework via reflection

using Cratis.Templating.Specs.for_TemplateInstantiator.given;

namespace Cratis.Templating.Specs.for_TemplateInstantiator;

public class when_the_output_directory_holds_only_admitted_entries : an_instantiator
{
    string _output = null!;
    InstantiationResult _result = null!;

    void Because()
    {
        var root = CreateTemplate(r =>
        {
            File.WriteAllText(Path.Combine(r, "file.txt"), "new");
            File.WriteAllText(Path.Combine(r, "README.md"), "template readme");
        });
        _output = Path.Combine(Path.GetTempPath(), "cratis-templating-specs", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_output);
        File.WriteAllText(Path.Combine(_output, "README.md"), "mine");
        _result = new TemplateInstantiator().Instantiate(
            TemplateConfigParser.ParseFile(Path.Combine(root, ".template.config", "template.json")),
            root,
            new InstantiationInputs("MyApp", _output, new Dictionary<string, string>(), AdmitsExistingEntry: (_, entry) => entry == "README.md"));
    }

    [Fact] void should_keep_the_existing_file() => File.ReadAllText(Path.Combine(_output, "README.md")).ShouldEqual("mine");
    [Fact] void should_report_the_kept_file() => string.Join(',', _result.KeptExisting!).ShouldEqual("README.md");
    [Fact] void should_write_the_new_files() => File.ReadAllText(Path.Combine(_output, "file.txt")).ShouldEqual("new");
}
