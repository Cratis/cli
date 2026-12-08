// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Spectre.Console;

namespace Cratis.Cli.for_StopCommand.when_stopping;

[Collection(CliSpecsCollection.Name)]
public class with_plain_output : given.a_docker_with_sandboxes
{
    StringWriter _output;
    int _result;

    void Establish()
    {
        Install("cratis-stage-aaa");
        _output = new StringWriter();
    }

    async Task Because()
    {
        if (OperatingSystem.IsWindows()) return;
        var original = AnsiConsole.Console;
        try
        {
            AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(_output), Ansi = AnsiSupport.No });
            _result = await CliApp.Create().RunAsync(["stop", "--output", OutputFormats.Plain]);
        }
        finally
        {
            AnsiConsole.Console = original;
        }
    }

    void Destroy() => _output.Dispose();

    [Unix.Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Unix.Fact] void should_identify_the_model_mount_in_the_stop_announcement() => _output.ToString().ShouldContain("/mnt/models [demo]");
}
