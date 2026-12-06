// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Spectre.Console.Cli;

namespace Cratis.Cli.Commands.Build.for_BuildConnectSettings;

public class when_parsing_deprecated_inputs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_accept_the_input_and_warn_without_echoing_its_value(bool option)
    {
        const string variable = "CRATIS_STUDIO_MCP_SECRET";
        var previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, option ? null : "fixture-marker");
            var app = new CommandApp<Probe>();
            (await app.RunAsync(option ? ["--mcp-client-id", "fixture-marker"] : [], TestContext.Current.CancellationToken)).ShouldEqual(0);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    public sealed class Probe : Command<BuildConnectSettings>
    {
        public override int Execute(CommandContext context, BuildConnectSettings settings, CancellationToken cancellationToken)
        {
            using var warnings = new StringWriter();
            settings.WarnIfDeprecated(warnings);
            warnings.ToString().Length.ShouldBeGreaterThan(0);
            warnings.ToString().ShouldNotContain("fixture-marker");
            return 0;
        }
    }
}
