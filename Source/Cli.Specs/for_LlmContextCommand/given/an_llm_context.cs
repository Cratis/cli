// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.LlmContext;
using Spectre.Console;

namespace Cratis.Cli.for_LlmContextCommand.given;

public class an_llm_context : a_command_catalog
{
    protected static JsonArray Groups(string catalog) => JsonNode.Parse(catalog)["commandGroups"].AsArray();

    protected static string[] GroupNames(JsonArray groups) => [.. groups.Select(group => group["name"].GetValue<string>())];

    protected static string[] TopLevelGroupNames() => [.. GroupNames(Groups(LlmContextCommand.BuildDescriptorJson())).Where(name => name != "(root)")];

    protected static string[] RootCommandNames() => GroupNames(Groups(LlmContextCommand.BuildDescriptorJson()).Single(group => group["name"].GetValue<string>() == "(root)")["commands"].AsArray());

    protected static async Task<(int ExitCode, string Output, string Error)> Run(params string[] options)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var previousOutput = Console.Out;
        var previousError = Console.Error;
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(error), Ansi = AnsiSupport.No });
            string[] args = ["llm-context", .. options];
            var exitCode = await CliApp.Create(console, args).RunAsync(args, TestContext.Current.CancellationToken);
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOutput);
            Console.SetError(previousError);
        }
    }
}
