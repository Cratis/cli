// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification.Frontend;

namespace Cratis.Cli.Extensions.for_FrontendRuntimeCheck;

public class when_stopping_a_node_process : Specification
{
    [Fact]
    async Task should_stop_a_child_and_its_descendant_when_cancelled()
    {
        Assert.SkipWhen(NodeRunner.FindExecutable() is null, "Node.js not found");
        const string parent =
            "const { spawn } = require('node:child_process');\n" +
            "spawn(process.execPath, ['-e', `\n" +
            "    const fs = require('node:fs');\n" +
            "    setInterval(() => fs.appendFileSync('heartbeat', '.'), 25);\n" +
            "`], { stdio: 'inherit' });\n" +
            "setInterval(() => {}, 1000);";
        var directory = Directory.CreateTempSubdirectory("cratis-specs-node-tree-");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(10));
        var running = new NodeRunner().Run(["-e", parent], directory.FullName, cancellation.Token);
        var heartbeat = new FileInfo(Path.Combine(directory.FullName, "heartbeat"));
        try
        {
            while (!File.Exists(heartbeat.FullName)) await Task.Delay(25, cancellation.Token);
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
            var length = heartbeat.Length;
            await Task.Delay(250, TestContext.Current.CancellationToken);
            heartbeat.Refresh();
            heartbeat.Length.ShouldEqual(length);
        }
        finally
        {
            await cancellation.CancelAsync();
            try
            {
                await running;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // Drain the cancelled execution before deleting its workspace.
            }

            directory.Delete(recursive: true);
        }
    }
}
