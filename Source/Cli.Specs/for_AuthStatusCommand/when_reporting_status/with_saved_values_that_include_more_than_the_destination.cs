// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Cli.for_AuthStatusCommand.when_reporting_status;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class with_saved_values_that_include_more_than_the_destination : given.an_auth_status
{
    [Theory]
    [InlineData("chronicle://fixture-user:fixture-pass@saved.example.test:35010/?fixture=value", "chronicle://saved.example.test:35010")]
    [InlineData("chronicle://saved.example.test:35010,backup.example.test:35011/?disableTls=true&fixture=value", "chronicle://saved.example.test:35010,backup.example.test:35011?disableTls=true")]
    [InlineData("chronicle+srv://saved.example.test:35010/?auth=none", "chronicle+srv://saved.example.test:35010")]
    [InlineData("chronicle://[2001:0db8::1]:35010", "chronicle://[2001:db8::1]:35010")]
    [InlineData("chronicle://fixture-user:fixture-pass@saved.example.test:35010/fixture-path", ChronicleConnectionString.HiddenConnectionString)]
    [InlineData("fixture-malformed-value", ChronicleConnectionString.HiddenConnectionString)]
    public async Task should_show_only_the_server_destination(string saved, string expected)
    {
        _configuration.Contexts["default"].Server = saved;

        await Execute();

        _status.RootElement.GetProperty("server").GetString().ShouldEqual(expected);
        _status.RootElement.GetRawText().ShouldNotContain("fixture-");
        _output.ToString().ShouldNotContain("fixture-");
    }

    [Theory]
    [InlineData("saved.example.test:35010", "saved.example.test:35010")]
    [InlineData("[2001:db8::1]:35010", "[2001:db8::1]:35010")]
    [InlineData("chronicle://fixture-user:fixture-pass@saved.example.test:35010", "chronicle://saved.example.test:35010")]
    [InlineData("fixture-user:fixture-pass@saved.example.test:35010/fixture-path?fixture=value", ChronicleConnectionString.HiddenConnectionString)]
    [InlineData("fixture-malformed-value", ChronicleConnectionString.HiddenConnectionString)]
    public async Task should_show_only_the_token_binding_destination(string saved, string expected)
    {
        _configuration.Contexts["default"].TokenServer = saved;

        await Execute();

        _status.RootElement.GetProperty("tokenServer").GetString().ShouldEqual(expected);
        _status.RootElement.GetRawText().ShouldNotContain("fixture-");
    }
}
