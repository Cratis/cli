// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_GenerateScreenplayCommand.given;

public class a_generate_screenplay_command_with_a_report_on_standard_output : a_generate_screenplay_command_with_a_report_file
{
    protected StringWriter _consoleOutput;
    TextWriter _previousOutput;

    void Establish()
    {
        _settings.Report = true;
        _settings.ReportFile = null;
        _settings.File = "MyApp.play";
        _previousOutput = Console.Out;
        _consoleOutput = new StringWriter();
        Console.SetOut(_consoleOutput);
    }

    void Destroy()
    {
        Console.SetOut(_previousOutput);
        _consoleOutput.Dispose();
    }
}
