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

    sealed class Response(int code, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => code == 0
            ? throw new HttpRequestException()
            : Task.FromResult(new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(body) });
    }
}
