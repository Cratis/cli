// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_RunCommand.given;

namespace Cratis.Cli.for_StageSession;

[Collection(CliSpecsCollection.Name)]
public class when_forwarding_docker_output : a_run_command
{
    TextWriter _previousOutput;
    StringWriter _output;

    void Establish()
    {
        _previousOutput = Console.Out;
        _output = new StringWriter();
        Console.SetOut(_output);
        if (OperatingSystem.IsWindows()) return;
        File.WriteAllText(Path.Combine(_tools, "docker"), "#!/bin/sh\ncase $1 in create) echo id; exit 0 ;; esac\nprintf 'out\\033put\\n'; printf 'err\\033or\\n' >&2\n");
    }

    [Unix.Fact] async Task should_preserve_streams_when_attached() => await Check(false);
    [Unix.Fact] async Task should_preserve_streams_when_following_detached_logs() => await Check(true);

    async Task Check(bool detached)
    {
        _output.GetStringBuilder().Clear();
        _error.GetStringBuilder().Clear();
        using var session = detached
            ? (await StageSession.StartDetached("name", "image", ["create"], false, TestContext.Current.CancellationToken))!
            : StageSession.Start("name", "image", ["run"], false)!;
        await session.WaitForExit(TestContext.Current.CancellationToken);
        _output.ToString().TrimEnd().ShouldEqual("output");
        _error.ToString().TrimEnd().ShouldEqual("error");
    }

    void Destroy()
    {
        Console.SetOut(_previousOutput);
        _output.Dispose();
    }
}
