// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable IDE0051 // Establish/Because are invoked by the Specification framework via reflection
#pragma warning disable RCS1213 // Establish/Because are invoked by the Specification framework via reflection

using Cratis.Templating.Specs.for_TemplateInstantiator.given;

namespace Cratis.Templating.Specs.for_TemplateInstantiator.when_instantiating;

public class and_a_source_or_include_leaves_the_template : an_instantiator
{
    static string IncludeManifest(string path) =>
        "{ \"name\": \"Spec\", \"shortName\": \"spec\", \"sources\": [ { \"include\": [\"*.txt\"] } ], \"specialCustomOperations\": { \"*.txt\": { \"operations\": [ { \"type\": \"include\", \"configuration\": { \"include\": " + System.Text.Json.JsonSerializer.Serialize(path) + ", \"token\": \"@@X@@\" } } ] } } }";

    static string SourceManifest(string path) =>
        "{ \"name\": \"Spec\", \"shortName\": \"spec\", \"sources\": [ { \"source\": " + System.Text.Json.JsonSerializer.Serialize(path) + " } ] }";

    static string Instantiate(string root, string manifest, string output)
    {
        File.WriteAllText(Path.Combine(root, ".template.config", "template.json"), manifest);
        new TemplateInstantiator().Instantiate(
            TemplateConfigParser.ParseFile(Path.Combine(root, ".template.config", "template.json")),
            root,
            new InstantiationInputs("App", output, new Dictionary<string, string>()));
        return output;
    }

    static string NewOutput() => Path.Combine(Path.GetTempPath(), "cratis-templating-specs", Guid.NewGuid().ToString("N"));

    static string TemplateInside(string parent) => CreateTemplate(
        root =>
        {
            File.WriteAllText(Path.Combine(root, "a.txt"), "a @@X@@");
            Directory.CreateDirectory(Path.Combine(root, "sub"));
            File.WriteAllText(Path.Combine(root, "sub", "frag.txt"), "fragment");
        });

    static string CreateOutsideFolder()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cratis-templating-specs", Guid.NewGuid().ToString("N"))).FullName;
        File.WriteAllText(Path.Combine(folder, "secret.txt"), "outside");
        return folder;
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../")]
    [InlineData("sub/../..")]
    public void should_refuse_a_relative_source_that_escapes(string source)
    {
        var root = TemplateInside(string.Empty);
        Catch.Exception(() => Instantiate(root, SourceManifest(source), NewOutput())).ShouldBeOfExactType<InvalidTemplateManifest>();
    }

    [Fact]
    void should_refuse_an_absolute_source_outside()
    {
        var root = TemplateInside(string.Empty);
        var outside = CreateOutsideFolder();
        Catch.Exception(() => Instantiate(root, SourceManifest(outside), NewOutput())).ShouldBeOfExactType<InvalidTemplateManifest>();
    }

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("sub/../../secret.txt")]
    public void should_refuse_an_include_that_escapes(string include)
    {
        var root = TemplateInside(string.Empty);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(root)!, "secret.txt"), "outside");
        Catch.Exception(() => Instantiate(root, IncludeManifest(include), NewOutput())).ShouldBeOfExactType<InvalidTemplateManifest>();
    }

    [Fact]
    void should_refuse_an_absolute_include_outside()
    {
        var root = TemplateInside(string.Empty);
        var outside = Path.Combine(CreateOutsideFolder(), "secret.txt");
        Catch.Exception(() => Instantiate(root, IncludeManifest(outside), NewOutput())).ShouldBeOfExactType<InvalidTemplateManifest>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_refuse_a_link_inside_pointing_outside(bool linkIsFile)
    {
        var root = TemplateInside(string.Empty);
        var outside = CreateOutsideFolder();
        try
        {
            if (linkIsFile)
            {
                File.CreateSymbolicLink(Path.Combine(root, "linked.txt"), Path.Combine(outside, "secret.txt"));
            }
            else
            {
                Directory.CreateSymbolicLink(Path.Combine(root, "linked"), outside);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        var output = NewOutput();
        Catch.Exception(() => Instantiate(root, SourceManifest("."), output)).ShouldBeOfExactType<InvalidTemplateManifest>();
    }

    [Theory]
    [InlineData(".")]
    [InlineData("./")]
    [InlineData("sub/..")]
    public void should_still_accept_a_source_inside(string source)
    {
        var root = TemplateInside(string.Empty);
        var output = Instantiate(root, SourceManifest(source), NewOutput());
        File.Exists(Path.Combine(output, "a.txt")).ShouldBeTrue();
    }

    [Fact]
    void should_still_accept_a_nested_source_and_an_include_inside()
    {
        var root = TemplateInside(string.Empty);
        var output = Instantiate(root, SourceManifest("sub"), NewOutput());
        File.Exists(Path.Combine(output, "frag.txt")).ShouldBeTrue();

        output = Instantiate(root, IncludeManifest("sub/frag.txt"), NewOutput());
        File.ReadAllText(Path.Combine(output, "a.txt")).ShouldEqual("a fragment");
    }

    [Fact]
    void should_write_nothing_when_a_later_file_has_an_include_that_escapes()
    {
        var root = TemplateInside(string.Empty);
        File.WriteAllText(Path.Combine(root, "z.txt"), "z @@X@@");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(root)!, "secret.txt"), "outside");
        const string manifest = "{ \"name\": \"Spec\", \"shortName\": \"spec\", \"sources\": [ { \"include\": [\"*.txt\"] } ], \"specialCustomOperations\": { \"z.txt\": { \"operations\": [ { \"type\": \"include\", \"configuration\": { \"include\": \"../secret.txt\", \"token\": \"@@X@@\" } } ] } } }";
        var output = NewOutput();
        Catch.Exception(() => Instantiate(root, manifest, output)).ShouldBeOfExactType<InvalidTemplateManifest>();
        (Directory.Exists(output) ? Directory.GetFiles(output, "*", SearchOption.AllDirectories) : []).ShouldBeEmpty();
    }

    [Fact]
    void should_refuse_an_include_that_is_a_link_pointing_outside()
    {
        var root = TemplateInside(string.Empty);
        var outside = CreateOutsideFolder();
        try
        {
            File.CreateSymbolicLink(Path.Combine(root, "sub", "linked-fragment.txt"), Path.Combine(outside, "secret.txt"));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        var output = NewOutput();
        Catch.Exception(() => Instantiate(root, IncludeManifest("sub/linked-fragment.txt"), output)).ShouldBeOfExactType<InvalidTemplateManifest>();
        (Directory.Exists(output) ? Directory.GetFiles(output, "*", SearchOption.AllDirectories) : []).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_report_a_link_loop_as_an_invalid_manifest(bool loopInSource)
    {
        var root = TemplateInside(string.Empty);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(root, "sub", "loop"), Path.Combine(root, "sub"));
            File.CreateSymbolicLink(Path.Combine(root, "sub", "self.txt"), Path.Combine(root, "sub", "self.txt"));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        var manifest = loopInSource ? SourceManifest(".") : IncludeManifest("sub/self.txt");
        var output = NewOutput();
        Catch.Exception(() => Instantiate(root, manifest, output)).ShouldBeOfExactType<InvalidTemplateManifest>();
    }
}
