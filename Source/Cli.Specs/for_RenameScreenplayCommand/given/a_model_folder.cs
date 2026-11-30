// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.for_RenameScreenplayCommand.given;

public class a_model_folder : Specification
{
    protected const string EventAddress = "Projects.Registration.Events.ProjectRegistered";
    protected const string RenamedEvent = "ProjectEnrolled";
    protected string _root;
    protected string _rootFile;
    protected string _eventsFile;
    protected string _catalog;
    protected int _exitCode;
    protected byte[] _output;

    void Establish()
    {
        _root = AiProjectPaths.PhysicalRoot(Directory.CreateTempSubdirectory("cratis-screenplay-").FullName);
        _rootFile = Write("application.play", string.Join(
            '\n',
            "concept ProjectId : Uuid",
            "concept ProjectName : String",
            "module Projects",
            "  feature Registration",
            "    slice StateChange Register",
            "      command RegisterProject",
            "        projectId ProjectId identifier",
            "        name ProjectName",
            "        produces ProjectRegistered",
            "          for projectId",
            "          projectId = projectId",
            "          name = name",
            "    import \"events.play\"",
            "module Administration",
            "  feature Settings",
            "    slice StateView Preferences"));
        _eventsFile = Write("events.play", string.Join(
            '\n',
            "slice StateChange Events",
            "  event ProjectRegistered",
            "    projectId ProjectId",
            "    name ProjectName"));
        _catalog = Path.Combine(_root, ".screenplay", "identities.json");
    }

    protected string Write(string relative, string source)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, source + "\n");
        return path;
    }

    protected ScreenplayWorkspace Reopen() => ScreenplayModelRoot.Open(_root).Workspace!;

    protected int Rename(string address, string name) =>
        ScreenplayRename.Run(_root, new() { Address = address, NewName = name }, new ScreenplayMcpRunner()).ExitCode;

    protected async Task Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.Environment[UpdateChecker.DisableEnvVar] = "1";
        start.Environment["NO_COLOR"] = "1";
        start.ArgumentList.Add(typeof(RenameScreenplayCommand).Assembly.Location);
        start.ArgumentList.Add("screenplay");
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        var stdout = ReadBytes(process.StandardOutput.BaseStream, timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        await Task.WhenAll(process.WaitForExitAsync(timeout.Token), stdout, stderr);
        _output = await stdout;
        _exitCode = process.ExitCode;
    }

    static async Task<byte[]> ReadBytes(Stream source, CancellationToken cancellationToken)
    {
        await using var bytes = new MemoryStream();
        await source.CopyToAsync(bytes, cancellationToken);
        return bytes.ToArray();
    }

    void Destroy() => Directory.Delete(_root, true);
}
