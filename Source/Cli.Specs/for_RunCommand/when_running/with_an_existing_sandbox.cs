// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Cli.for_RunCommand.when_running;

[Collection(CliSpecsCollection.Name)]
public class with_an_existing_sandbox : given.a_serving_stage
{
    const string Sandbox = "cratis-stage-a1b2c3d4";
    const string Id = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    const string Operation = "d4c3b2a1b61545638580c58909b99b0c";

    public static bool NonWindows => !OperatingSystem.IsWindows();

    [Theory(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))]
    [InlineData("same", false)]
    [InlineData("symlink", true)]
    [InlineData("case", false)]
    [InlineData("file", false)]
    public async Task should_restart_only_after_docker_confirms_removal(string source, bool force)
    {
        var mount = source switch
        {
            "symlink" => AliasedSource(),
            "case" => Path.Combine(Path.GetDirectoryName(_folder)!, "MODELS"),
            "file" => Path.Combine(_folder, "invoicing.play"),
            _ => _folder
        };
        var same = source != "case" || Directory.Exists(mount);
        if (!same) Directory.CreateDirectory(mount);
        await Docker(mount, force, Sandbox, source == "symlink" ? string.Empty : Operation, "cratis/stage:latest");

        var result = await Run(_folder, "--port", _port.ToString(CultureInfo.InvariantCulture), "--detach");

        result.ShouldEqual(same ? ExitCodes.Success : ExitCodes.ServerError);
        if (same)
        {
            DockerArguments.ShouldContain($"stop {Id}");
            DockerArguments.ShouldContain("confirmed gone");
            if (force) DockerArguments.ShouldContain($"rm -f {Id}");
        }
        else
        {
            AssertExistingSandboxWasNotStopped(Sandbox);
        }
    }

    [Theory(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))]
    [InlineData("different")]
    [InlineData("unknown")]
    [InlineData("unreadable")]
    [InlineData("unowned")]
    [InlineData("unowned_stage")]
    public async Task should_keep_the_conflicting_container_and_report_the_occupied_port(string source)
    {
        var mount = source switch
        {
            "different" => Directory.CreateDirectory(Path.Combine(_tools, "other [project]")).FullName,
            "unknown" or "unreadable" => null,
            _ => _folder
        };
        var owned = source is not ("unowned" or "unowned_stage");
        var name = source == "unowned_stage" ? "unowned-cratis-stage-a1b2c3d4" : Sandbox;
        await Docker(mount, false, name, owned ? Operation : string.Empty, source == "unowned" ? "other-image" : "cratis/stage:latest", source == "unreadable");

        var port = _port.ToString(CultureInfo.InvariantCulture);
        var result = await Run(_folder, "--port", port, "--detach");

        result.ShouldEqual(ExitCodes.ServerError);
        AssertExistingSandboxWasNotStopped(name);
        using var error = JsonDocument.Parse(_error.ToString());
        var message = error.RootElement.GetProperty("message").GetString();
        var suggestion = error.RootElement.GetProperty("suggestion").GetString();
        message.ShouldContain(port);
        if (source == "different") message.ShouldContain(mount!);
        if (owned) suggestion.ShouldContain($"cratis stop {Sandbox}");
        else suggestion.ShouldNotContain("cratis stop");
    }

    void AssertExistingSandboxWasNotStopped(string name)
    {
        // Docker may be asked to clean up the attempted replacement; it must not be asked to stop the existing one.
        string[] protectedCommands = [$"stop {Id}", $"stop {name}", $"rm -f {Id}", $"rm -f {name}"];
        DockerArguments.Intersect(protectedCommands, StringComparer.Ordinal).ShouldBeEmpty();
    }

    string AliasedSource()
    {
        var parent = Path.GetDirectoryName(_folder)!;
        var alias = Directory.CreateSymbolicLink(Path.Combine(parent, "alias"), parent);
        return $"{alias.FullName}/tools/../models/";
    }

    async Task Docker(string? mount, bool force, string sandbox, string operation, string image, bool unreadable = false)
    {
        var mountFile = Path.Combine(_tools, "mount");
        if (mount is not null) await File.WriteAllTextAsync(mountFile, $"{JsonSerializer.Serialize(mount)}\n");
        var removed = Path.Combine(_tools, "removed");
        var confirmed = Path.Combine(_tools, "confirmed");
        var pipe = Path.Combine(_tools, "stop-pipe");
        var port = _port.ToString(CultureInfo.InvariantCulture);
        var inspect = unreadable ? "exit 1" : $"if [ -e '{mountFile}' ]; then /bin/cat '{mountFile}'; fi";
        var stop = force ? "true" : $": > '{removed}'";
        var label = JsonSerializer.Serialize(operation);
        await File.WriteAllTextAsync(Path.Combine(_tools, "docker"),
            "#!/bin/sh\ncase \"$1\" in\n" +
            $"ps) case \"$*\" in *'id={Id}'*) if [ -e '{removed}' ]; then printf '%s\\n' 'confirmed gone' >> '{_dockerArguments}'; : > '{confirmed}'; else printf '%s\\n' '{Id}'; fi ;;\n" +
            $"*--format*) printf '%s\\t%s\\t%s\\t%s\\t%s\\n' '{sandbox}' '{Id}' '{label}' '{image}' '127.0.0.1:{port}->9090/tcp' ;; esac ;;\n" +
            $"inspect) {inspect} ;;\n" +
            $"stop) printf '%s\\n' \"$*\" >> '{_dockerArguments}'; if [ \"$2\" = '{Id}' ]; then {stop}; fi ;;\n" +
            $"rm) printf '%s\\n' \"$*\" >> '{_dockerArguments}'; if [ \"$3\" = '{Id}' ]; then : > '{removed}'; fi ;;\n" +
            $"run) if [ ! -e '{confirmed}' ]; then printf '%s\\n' 'docker: Error response from daemon: Bind for 127.0.0.1:{port} failed: port is already allocated' >&2; exit 125; fi ;;\n" +
            $"logs) read stopped < '{pipe}' ;;\nesac\n");
    }
}
