// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary.given;

namespace Cratis.Cli.for_InitCommand;

[Collection(CliSpecsCollection.Name)]
public class when_the_ignore_file_is_linked
{
    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    [Fact(Skip = "Creating symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    public async Task should_report_a_validation_error_without_initializing_the_project()
    {
        using var workspace = new a_project();
        File.CreateSymbolicLink(workspace.IgnoreFile, workspace.OutsideFile);
        var previousDirectory = Directory.GetCurrentDirectory();
        var previousError = Console.Error;
        await using var error = new StringWriter();
        var cancellationToken = TestContext.Current.CancellationToken;
        int exitCode;
        try
        {
            Directory.SetCurrentDirectory(workspace.Root);
            Console.SetError(error);
            var context = new CommandContext([], Substitute.For<IRemainingArguments>(), "init", null);
            exitCode = await new InitCommand().ExecuteAsync(context, new() { Tool = "pi", Output = OutputFormats.JsonCompact }, cancellationToken);
        }
        finally
        {
            Console.SetError(previousError);
            Directory.SetCurrentDirectory(previousDirectory);
        }

        exitCode.ShouldEqual(ExitCodes.ValidationError);
        JsonElement.Parse(error.ToString()).GetProperty("error").GetString().ShouldEqual(ExitCodes.ValidationErrorCode);
        (await File.ReadAllTextAsync(workspace.OutsideFile, cancellationToken)).ShouldEqual(a_project.Sentinel);
        File.Exists(Path.Combine(workspace.Root, "CHRONICLE.md")).ShouldBeFalse();
        File.Exists(Path.Combine(workspace.Root, "AGENTS.md")).ShouldBeFalse();
    }
}
