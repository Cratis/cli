// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.for_StageAdmissionWarnings;

public class when_reading_optional_admission : Specification
{
    [Theory]
    [InlineData(404, "")]
    [InlineData(0, "")]
    [InlineData(200, "<html>")]
    [InlineData(200, "{}")]
    [InlineData(200, "{\"engine\":\"semantic\",\"entries\":[{\"status\":\"unsupported\",\"artifact\":\"owner\",\"capability\":\"Command\",\"details\":\"STAGE-IMPL-003: NotExecuted\"}]}")]
    async Task should_not_warn_when_no_body_refusal_is_available(int code, string body)
    {
        using var client = new HttpClient(new Response(code, body));
        var warnings = await StageAdmissionWarnings.Fetch(new Uri("http://localhost/stage/semantic/admission"), CancellationToken.None, client);
        warnings.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("7b90d9e9a", "Billing.play", 10)]
    [InlineData("6.4.1", null, 0)]
    async Task should_use_only_the_coordinate_in_the_captured_report(string version, string? path, int line)
    {
        var body = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "for_StageAdmissionWarnings", $"admission-{version}.json"), TestContext.Current.CancellationToken);
        var warnings = await ReadWarnings(body);
        warnings.Count.ShouldBeGreaterThan(0);
        warnings[0].Location?.Path.ShouldEqual(path);
        (warnings[0].Location?.Line ?? 0).ShouldEqual(line);
        warnings[0].Artifact.ShouldEqual("model");
        warnings[0].Details.ShouldEqual("STAGE-ESM-019: Validation body refused");
    }

    [Fact]
    async Task should_not_echo_arbitrary_artifact_or_diagnostic_text()
    {
        const string body = """{"engine":"semantic","entries":[{"status":"unsupported","capability":"Command","artifact":"/private/secret","details":"STAGE-ESM-022: token=secret"}]}""";
        var warning = (await ReadWarnings(body)).Single();
        warning.Details.ShouldEqual("STAGE-ESM-022: Validation body refused");
        warning.Artifact.ShouldEqual("model");
    }

    static async Task<IReadOnlyList<StageRuntimeIssue>> ReadWarnings(string body)
    {
        using var client = new HttpClient(new Response(200, body));
        return await StageAdmissionWarnings.Fetch(new Uri("http://localhost/stage/semantic/admission"), CancellationToken.None, client);
    }

    sealed class Response(int code, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => code == 0
            ? throw new HttpRequestException()
            : Task.FromResult(new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(body) });
    }
}
