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
    [InlineData("debug", "", "chronicle://reports.example.test:35010")]
    [InlineData("diagnose", "", "chronicle://reports.example.test:35010")]
    [InlineData("debug", "&h%6Fst=fixture-override.test", ChronicleConnectionString.HiddenConnectionString)]
    [InlineData("diagnose", "&h%6Fst=fixture-override.test", ChronicleConnectionString.HiddenConnectionString)]
    public async Task should_omit_user_information_and_option_values(string surface, string options, string expected)
    {
        const string user = "fixture-user";
        const string password = "fixture-pass";
        const string firstOption = "fixture-first";
        const string secondOption = "fixture-second";
        const string otherOption = "fixture-path";
        const string hostOption = "fixture-override.test";
        var server = $"chronicle://{user}:{password}@reports.example.test:35010/?%61piKey={firstOption}&api%4Bey={secondOption}&certificatePath={otherOption}{options}";

        var (output, address) = await Capture(surface, server);

        address.ShouldEqual(expected);
        new[] { user, password, firstOption, secondOption, otherOption, hostOption }
            .Any(value => output.Contains(value, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("debug", "reports.example.test:35010/?h%6Fst=fixture-override.test&port=1")]
    [InlineData("diagnose", "reports.example.test:35010/?h%6Fst=fixture-override.test&port=1")]
    [InlineData("debug", "reports.example.test:35010/?pOrT=35010")]
    [InlineData("diagnose", "reports.example.test:35010/?pOrT=35010")]
    [InlineData("debug", "reports.example.test:35010,backup.example.test:35011/?servers=fixture-override.test:9")]
    [InlineData("diagnose", "reports.example.test:35010,backup.example.test:35011/?servers=fixture-override.test:9")]
    [InlineData("debug", "reports.example.test:35010/?scheme=chronicle%2Bsrv")]
    [InlineData("diagnose", "reports.example.test:35010/?scheme=chronicle%2Bsrv")]
    [InlineData("debug", "reports.example.test:35010/?%55sername=fixture-user")]
    [InlineData("diagnose", "reports.example.test:35010/?%55sername=fixture-user")]
    [InlineData("debug", "reports.example.test:35010/?Password=fixture-password")]
    [InlineData("diagnose", "reports.example.test:35010/?Password=fixture-password")]
    public async Task should_hide_addresses_with_authority_options(string surface, string server)
    {
        var (output, address) = await Capture(surface, $"chronicle://{server}");

        address.ShouldEqual(ChronicleConnectionString.HiddenConnectionString);
        output.ShouldNotContain("fixture-");
    }

    [Theory]
    [InlineData("debug", "chronicle://reports.example.test:fixture-invalid-port")]
    [InlineData("diagnose", "chronicle://reports.example.test:fixture-invalid-port")]
    [InlineData("debug", "chronicle://fixture-ambiguous/?apiKey=fixture-option@reports.example.test")]
    [InlineData("diagnose", "chronicle://fixture-ambiguous/?apiKey=fixture-option@reports.example.test")]
    [InlineData("debug", "chronicle://fixture-unencoded/fixture-password@reports.example.test")]
    [InlineData("diagnose", "chronicle://fixture-unencoded/fixture-password@reports.example.test")]
    [InlineData("debug", "chronicle://reports.example.test:35010/?disableTls=true&skipTlsValidation=fixture-invalid")]
    [InlineData("diagnose", "chronicle://reports.example.test:35010/?disableTls=true&skipTlsValidation=fixture-invalid")]
    public async Task should_hide_an_invalid_or_ambiguous_endpoint(string surface, string server)
    {
        var (output, address) = await Capture(surface, server);

        address.ShouldEqual(ChronicleConnectionString.HiddenConnectionString);
        output.ShouldNotContain("fixture-");
    }

    [Theory]
    [InlineData("debug", "chronicle://reports.example.test:35010,backup.example.test:35011/?disableTls=true&skipTlsValidation=false", "chronicle://reports.example.test:35010,backup.example.test:35011?disableTls=true")]
    [InlineData("diagnose", "chronicle://reports.example.test:35010,backup.example.test:35011/?disableTls=true&skipTlsValidation=false", "chronicle://reports.example.test:35010,backup.example.test:35011?disableTls=true")]
    [InlineData("debug", "chronicle+srv://reports.example.test:35010/?auth=none", "chronicle+srv://reports.example.test:35010")]
    [InlineData("diagnose", "chronicle+srv://reports.example.test:35010/?auth=none", "chronicle+srv://reports.example.test:35010")]
    [InlineData("debug", "Chronicle://Reports.Example.Test/?disableTls=false&skipTlsValidation=false", "chronicle://reports.example.test:35000?skipTlsValidation=false")]
    [InlineData("diagnose", "Chronicle://Reports.Example.Test/?disableTls=false&skipTlsValidation=false", "chronicle://reports.example.test:35000?skipTlsValidation=false")]
    [InlineData("debug", "chronicle://[2001:0db8::1]:35010", "chronicle://[2001:db8::1]:35010")]
    [InlineData("diagnose", "chronicle://[2001:0db8::1]:35010", "chronicle://[2001:db8::1]:35010")]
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
