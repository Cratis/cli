// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class with_the_remote_option : given.a_home_and_a_project
{
    int _exitCode;

    async Task Because()
    {
        var specs = GetType().Assembly.Location;
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _project,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["HOME"] = _home;
        string[] arguments = ["exec", "--runtimeconfig", Path.ChangeExtension(specs, ".runtimeconfig.json"), "--depsfile", Path.ChangeExtension(specs, ".deps.json"), typeof(DirectMcpCommand).Assembly.Location,
            "direct", "mcp", "install", "--remote", "--client", "claude", "--scope", "project", "--url", Origin, "--no-tenant", "-o", "json-compact"];
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var child = new Process { StartInfo = start };
        child.Start().ShouldBeTrue();
        var output = child.StandardOutput.ReadToEndAsync();
        var errors = child.StandardError.ReadToEndAsync();
        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await child.WaitForExitAsync(deadline.Token);
            _exitCode = child.ExitCode;
        }
        finally
        {
            if (!child.HasExited) child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync();
            await Task.WhenAll(output, errors);
        }
    }

    [Fact] void should_register_without_a_stored_login() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_write_the_remote_endpoint() => ReadJson(ProjectFile(".mcp.json"))["mcpServers"]["cratis-direct"]["url"].GetValue<string>().ShouldEqual($"{Origin}/mcp");
}
