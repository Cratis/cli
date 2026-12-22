// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
public class and_both_outputs_are_written_to_files : given.a_generate_screenplay_command_with_a_report_file
{
    int _result;
    StringWriter _summary;
    TextWriter _previousOutput;
    string _playPath;

    void Establish()
    {
        _settings.File = "MyApp.play";
        _playPath = Path.Combine(_folder, _settings.File);
        GenerateWith(Report(CanonicalBytes));
        _previousOutput = Console.Out;
        _summary = new StringWriter();
        Console.SetOut(_summary);
    }

    async Task Because() => _result = await Execute();

    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Fact] void should_write_the_screenplay_file() => File.ReadAllBytes(_playPath).ShouldEqual(Encoding.UTF8.GetBytes(GeneratedSource));
    [Fact] void should_write_the_report_file() => File.ReadAllBytes(_reportPath).ShouldEqual([.. CanonicalBytes]);
    [Fact] void should_include_the_report_path_in_the_summary() => JsonElement.Parse(_summary.ToString()).GetProperty("report").GetString().ShouldEqual(_reportPath);

    void Destroy()
    {
        Console.SetOut(_previousOutput);
        _summary.Dispose();
    }
}
