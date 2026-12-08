// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Cli.for_RunCommand.when_running;

[Collection(CliSpecsCollection.Name)]
public class with_an_occupied_host_port : given.a_run_command
{
    public static bool NonWindows => !OperatingSystem.IsWindows();

    [Theory(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))]
    [InlineData(false, 19191, "Bind for 127.0.0.1:19191 failed: port is already allocated")]
    [InlineData(true, 19192, "ports are not available: exposing port TCP 0.0.0.0:19192 -> 127.0.0.1:0: listen tcp 0.0.0.0:19192: bind: address already in use")]
    [InlineData(false, 19193, "failed to bind host port for [::]:19193:172.17.0.2:9090/tcp: address already in use")]
    public async Task should_report_the_occupied_port_as_a_startup_error(bool detach, int port, string dockerError)
    {
        if (OperatingSystem.IsWindows()) return;
        var cancellationToken = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Combine(_folder, "invoicing.play"), "domain Invoicing\n", cancellationToken);
        var docker = Path.Combine(_tools, "docker");
        await File.WriteAllTextAsync(docker, $"#!/bin/sh\nif [ \"$1\" = run ]; then printf '%s\\n' 'docker: Error response from daemon: {dockerError}' >&2; exit 125; fi\n", cancellationToken);
        File.SetUnixFileMode(docker, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var portText = port.ToString(CultureInfo.InvariantCulture);
        var result = await Run([_folder, "--port", portText, .. detach ? new[] { "--detach" } : []]);

        result.ShouldEqual(ExitCodes.ServerError);
        using var error = JsonDocument.Parse(_error.ToString());
        var message = error.RootElement.GetProperty("message").GetString();
        message.ShouldContain(portText);
        message.ShouldContain("already in use");
    }
}
