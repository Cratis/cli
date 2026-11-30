// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Cli.given;

namespace Cratis.Cli.for_ChronicleDiagnosticAddress;

[Collection(CliSpecsCollection.Name)]
public class when_reporting_the_server : a_temp_config_directory
{
    [Theory]
    [InlineData("debug")]
    [InlineData("diagnose")]
    public async Task should_omit_user_information_and_option_values(string surface)
    {
        const string user = "fixture-user";
        const string password = "fixture-pass";
        const string firstOption = "fixture-first";
        const string secondOption = "fixture-second";
        const string otherOption = "fixture-path";
        const string hostOption = "fixture-override.test";
        var server = $"chronicle://{user}:{password}@reports.example.test:35010/?%61piKey={firstOption}&api%4Bey={secondOption}&certificatePath={otherOption}&h%6Fst={hostOption}";

        var (output, _) = await Capture(surface, server);

        new[] { user, password, firstOption, secondOption, otherOption, hostOption }
            .Any(value => output.Contains(value, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("debug", "chronicle://reports.example.test:fixture-invalid-port")]
    [InlineData("diagnose", "chronicle://reports.example.test:fixture-invalid-port")]
    [InlineData("debug", "chronicle://fixture-ambiguous/?apiKey=fixture-option@reports.example.test")]
    [InlineData("diagnose", "chronicle://fixture-ambiguous/?apiKey=fixture-option@reports.example.test")]
    [InlineData("debug", "chronicle://fixture-unencoded/fixture-password@reports.example.test")]
    [InlineData("diagnose", "chronicle://fixture-unencoded/fixture-password@reports.example.test")]
    public async Task should_hide_an_invalid_or_ambiguous_endpoint(string surface, string server)
    {
        var (output, address) = await Capture(surface, server);

        address.ShouldEqual(ChronicleConnectionString.HiddenConnectionString);
        output.ShouldNotContain("fixture-");
    }

    [Theory]
    [InlineData("debug", "chronicle://reports.example.test:35010,backup.example.test:35011/?disableTls=true", "chronicle://reports.example.test:35010,backup.example.test:35011?disableTls=true")]
    [InlineData("diagnose", "chronicle://reports.example.test:35010,backup.example.test:35011/?disableTls=true", "chronicle://reports.example.test:35010,backup.example.test:35011?disableTls=true")]
    [InlineData("debug", "chronicle+srv://reports.example.test:35010/?auth=none", "chronicle+srv://reports.example.test:35010")]
    [InlineData("diagnose", "chronicle+srv://reports.example.test:35010/?auth=none", "chronicle+srv://reports.example.test:35010")]
    public async Task should_identify_the_configured_endpoints(string surface, string server, string expected)
    {
        var (_, address) = await Capture(surface, server);

        address.ShouldEqual(expected);
    }

    static async Task<(string Output, string? Address)> Capture(string surface, string server)
    {
        await using var writer = new StringWriter();
        if (surface == "debug")
        {
            var previous = Console.Error;
            try
            {
                Console.SetError(writer);
                await new DebugCommand().ExecuteAsync(
                    new CommandContext([], Substitute.For<IRemainingArguments>(), "test", null),
                    new ChronicleSettings { Server = server, Debug = true, Output = OutputFormats.JsonCompact },
                    CancellationToken.None);
            }
            finally
            {
                Console.SetError(previous);
            }

            const string prefix = "[debug] server:";
            var output = writer.ToString();
            var line = output.Split(Environment.NewLine).Single(line => line.StartsWith(prefix, StringComparison.Ordinal));
            return (output, line[prefix.Length..].Trim());
        }

        var previousOutput = Console.Out;
        try
        {
            Console.SetOut(writer);
            DiagnoseCommand.Render(OutputFormats.JsonCompact, new DiagnoseData(
                server, "store", "ns", true, null, null, ["store"], 0, 0, 0, 0, 0, 0, 10, DateTimeOffset.UtcNow));
        }
        finally
        {
            Console.SetOut(previousOutput);
        }

        var report = writer.ToString();
        return (report, JsonElement.Parse(report).GetProperty("connection").GetProperty("server").GetString());
    }

    sealed class DebugCommand : ChronicleCommand<ChronicleSettings>
    {
        protected override Task<int> ExecuteConnectedAsync(ChronicleConnectionString connectionString, ChronicleSettings settings, string format, CancellationToken cancellationToken) =>
            Task.FromResult(ExitCodes.Success);

        protected override Task<int> ExecuteCommandAsync(IServices services, ChronicleSettings settings, string format) =>
            Task.FromResult(ExitCodes.Success);
    }
}
