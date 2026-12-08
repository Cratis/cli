// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_running;

[Collection(CliSpecsCollection.Name)]
public class with_an_attached_sandbox_that_survives_cancellation : given.a_serving_stage
{
    [Unix.Fact]
    public async Task should_remove_the_sandbox_even_when_the_docker_client_does_not()
    {
        var started = Path.Combine(_tools, "started");
        var removed = Path.Combine(_tools, "removed");
        var pipe = Path.Combine(_tools, "stop-pipe");
        var token = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(
            Path.Combine(_tools, "docker"),
            $"#!/bin/sh\ncase \"$1\" in\nrun) : > '{started}'; read stopped < '{pipe}' ;;\n" +
            $"rm) if [ \"$2\" != -f ]; then exit 1; fi; : > '{removed}'; printf '%s\\n' removed > '{pipe}' ;;\n" +
            $"ps) if [ ! -e '{removed}' ]; then printf '%s\\n' stage-id; fi ;;\nesac\n",
            token);

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellation.CancelAfter(TimeSpan.FromSeconds(30));
        using var watcher = new FileSystemWatcher(_tools, "started");
        watcher.Created += (_, _) => cancellation.Cancel();
        watcher.EnableRaisingEvents = true;
        var result = await new RunCommand().ExecuteAsync(
            null!,
            new RunSettings { Path = _folder, Port = _port, Output = OutputFormats.JsonCompact },
            cancellation.Token);

        File.Exists(started).ShouldBeTrue();
        File.Exists(removed).ShouldBeTrue();
        result.ShouldEqual(ExitCodes.Success);
    }
}
