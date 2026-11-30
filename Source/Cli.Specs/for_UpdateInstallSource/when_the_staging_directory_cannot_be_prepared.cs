// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Version;

namespace Cratis.Cli.for_UpdateInstallSource;

[Collection(CliSpecsCollection.Name)]
public class when_the_staging_directory_cannot_be_prepared : Specification
{
    const string DotNetHostPath = "DOTNET_HOST_PATH";
    DirectoryInfo _localData = null!;
    string _stagingPath = null!;
    TextWriter _previousError = null!;
    StringWriter _error = null!;
    string? _previousHost;
    int? _exitCode;

    void Establish()
    {
        _localData = Directory.CreateTempSubdirectory("cratis-local-data-");
        _stagingPath = Path.Combine(_localData.FullName, "Cratis");
        File.WriteAllText(_stagingPath, string.Empty);
        var dotnet = Path.Combine(_localData.FullName, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        File.WriteAllText(dotnet, string.Empty);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(dotnet, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        _previousHost = Environment.GetEnvironmentVariable(DotNetHostPath);
        Environment.SetEnvironmentVariable(DotNetHostPath, dotnet);
        _previousError = Console.Error;
        _error = new StringWriter();
        Console.SetError(_error);
    }

    async Task Because() => _exitCode = await SelfUpdateCommand.RunWithStagingErrorOutput(
        OutputFormats.Json,
        () => CliUpdate.RunDotNetToolUpdate(
            "1.2.3",
            _localData.FullName,
            _ => throw new InvalidOperationException("Unexpected process launch"),
            _localData.FullName));

    [Fact]
    void should_report_the_staging_directory_with_a_nonzero_exit_code()
    {
        _exitCode.ShouldEqual(ExitCodes.ServerError);
        using var output = JsonDocument.Parse(_error.ToString());
        output.RootElement.GetProperty("error").GetString().ShouldEqual(ExitCodes.ServerErrorCode);
        output.RootElement.GetProperty("suggestion").GetString().ShouldContain(_stagingPath);
    }

    void Destroy()
    {
        Console.SetError(_previousError);
        _error.Dispose();
        Environment.SetEnvironmentVariable(DotNetHostPath, _previousHost);
        _localData.Delete(recursive: true);
    }
}
