// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_TemplateOutputBoundary.given;

public class a_template_invocation : Specification
{
    protected const string DefaultName = "Sample.App";
    protected const string OutputFile = "sample.txt";
    protected const string TemplateContent = "Sample output";
    const string OutsideContent = "Keep the existing content";

    protected string _sandbox;
    protected string _invocation;
    protected string _outside;
    string _template;
    string _previousDirectory;
    TextWriter _previousOutput;
    StringWriter _console;

    void Establish()
    {
        _sandbox = Directory.CreateTempSubdirectory("cratis-specs-template-output-").FullName;
        _invocation = Directory.CreateDirectory(Path.Combine(_sandbox, "invocation")).FullName;
        _outside = Directory.CreateDirectory(Path.Combine(_sandbox, "outside")).FullName;
        _template = Directory.CreateDirectory(Path.Combine(_sandbox, "template")).FullName;
        Directory.CreateDirectory(Path.Combine(_template, ".template.config"));
        File.WriteAllText(Path.Combine(_template, OutputFile), TemplateContent);
        File.WriteAllText(Path.Combine(_outside, OutputFile), OutsideContent);

        _previousDirectory = Environment.CurrentDirectory;
        _previousOutput = Console.Out;
        _console = new StringWriter();
        Console.SetOut(_console);
        Environment.CurrentDirectory = _invocation;
        NewCommandArguments.Partition([]);
    }

    protected void SetManifest(string defaultName, string target = ".") =>
        File.WriteAllText(Path.Combine(_template, ".template.config", "template.json"), JsonSerializer.Serialize(new
        {
            identity = "Spec.Sample",
            name = "Sample",
            shortName = "sample",
            defaultName,
            preferNameDirectory = true,
            sources = new[] { new { target } }
        }));

    protected Task<int> New(params string[] arguments) => CliApp.Create().RunAsync(
        ["new", "sample", "--template-path", _template, "--language", "csharp", "--no-prompts", "--format", "json", .. arguments],
        TestContext.Current.CancellationToken);

    protected void ShouldLeaveOutsideUnchanged()
    {
        Directory.EnumerateFileSystemEntries(_outside).ShouldEqual([Path.Combine(_outside, OutputFile)]);
        File.ReadAllText(Path.Combine(_outside, OutputFile)).ShouldEqual(OutsideContent);
    }

    void Destroy()
    {
        Environment.CurrentDirectory = _previousDirectory;
        Console.SetOut(_previousOutput);
        _console.Dispose();
        Directory.Delete(_sandbox, recursive: true);
    }
}
