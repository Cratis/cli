// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_SpecsCommand.given;

public class a_model_with_specifications : Specification
{
    protected const string CommandSpecification = "Projects.Registration.Register.RegisteringAProject";
    protected const string RejectionSpecification = "Projects.Registration.Register.RejectingAShortCode";
    protected const string RenamedRejectionSpecification = "Projects.Registration.Register.RefusingAShortCode";
    protected const string QuerySpecification = "Projects.Registration.Lookup.ShowingARegisteredProject";
    protected const string SliceScope = "Projects.Registration.Register";

    protected string _root;
    protected string _modelFile;
    protected string _catalog;

    void Establish()
    {
        _root = AiProjectPaths.PhysicalRoot(Directory.CreateTempSubdirectory("cratis-specs-").FullName);
        _catalog = Path.Combine(_root, ".screenplay", "identities.json");
        _modelFile = Write("application.play", string.Join(
            '\n',
            "concept ProjectCode : String",
            "  validate",
            "    min 2",
            "module Projects",
            "  feature Registration",
            "    slice StateChange Register",
            "      command RegisterProject",
            "        code ProjectCode identifier",
            "        produces ProjectRegistered",
            "          for code",
            "          code = code",
            "      event ProjectRegistered",
            "        code ProjectCode",
            "      specification RegisteringAProject",
            "        when RegisterProject",
            "          code = \"abc\"",
            "        then ProjectRegistered",
            "          code = \"abc\"",
            "      specification RejectingAShortCode",
            "        when RegisterProject",
            "          code = \"a\"",
            "        then error",
            "    slice StateView Lookup",
            "      readmodel ProjectSummary",
            "        code ProjectCode",
            "      query ProjectByCode => ProjectSummary optional",
            "        by code ProjectCode",
            "      projection ProjectSummaryProjection => ProjectSummary",
            "        from ProjectRegistered key code",
            "          code = code",
            "      specification ShowingARegisteredProject",
            "        given ProjectRegistered",
            "          for \"abc\"",
            "          code = \"abc\"",
            "        when query ProjectByCode",
            "          code = \"abc\"",
            "        then result",
            "          code = \"abc\""));
    }

    protected string Write(string relative, string source)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, source + "\n");
        return path;
    }

    protected void Rewrite(string authored, string replacement)
    {
        // Replacing one authored fragment keeps each case's statement of what it changed next to its assertions.
        var source = File.ReadAllText(_modelFile);
        source.ShouldContain(authored);
        File.WriteAllText(_modelFile, source.Replace(authored, replacement, StringComparison.Ordinal));
    }

    protected void PersistIdentities() =>
        ScreenplayRename.Run(_root, new() { Address = RejectionSpecification, NewName = "RefusingAShortCode" }, new ScreenplayMcpRunner())
            .ExitCode.ShouldEqual(0);

    protected Task<CommandOutcome> Run(params string[] arguments) => RunFrom(_root, arguments);

    protected static async Task<CommandOutcome> RunFrom(string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.Environment[UpdateChecker.DisableEnvVar] = "1";
        start.Environment["NO_COLOR"] = "1";
        start.ArgumentList.Add(typeof(SpecsCommand).Assembly.Location);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        var stdout = ReadBytes(process.StandardOutput.BaseStream, timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        await Task.WhenAll(process.WaitForExitAsync(timeout.Token), stdout, stderr);
        return new(process.ExitCode, await stdout, await stderr);
    }

    protected static JsonElement Row(JsonElement report, string address) =>
        report.GetProperty("results").EnumerateArray().Single(result => result.GetProperty("address").GetString() == address);

    protected static string[] Outcomes(JsonElement report) =>
        [.. report.GetProperty("results").EnumerateArray().Select(result => result.GetProperty("outcome").GetString()!)];

    static async Task<byte[]> ReadBytes(Stream source, CancellationToken cancellationToken)
    {
        await using var bytes = new MemoryStream();
        await source.CopyToAsync(bytes, cancellationToken);
        return bytes.ToArray();
    }

    void Destroy() => Directory.Delete(_root, true);
}
