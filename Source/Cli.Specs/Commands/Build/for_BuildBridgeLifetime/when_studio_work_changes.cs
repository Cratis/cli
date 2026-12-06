// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Build.for_BuildBridgeLifetime;

public class when_studio_work_changes : given.a_builder_client
{
    const string FirstChat = $"work/{given.an_order.SliceId}/ai/chat";
    const string NextChat = $"work/{given.an_order.GoneSliceId}/ai/chat";
    const string NextOrder = "a-new-order";

    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly CancellationTokenSource _guard = new(TimeSpan.FromSeconds(15));
    readonly HttpClient _agent = new();
    StudioAiBridge _bridge;
    HttpStatusCode _pending;
    HttpStatusCode _retired;
    HttpStatusCode _current;
    string _redacted;
    string _firstToken;
    string _nextToken;

    void Establish()
    {
        _studio.BeforeAnswer = PauseFirstCall;
        _bridge = StudioAiBridge.Start(_client, _ => { });
        _bridge.Bind(given.an_order.SliceId, given.an_order.OrderId);
        _firstToken = _bridge.Environment()["OPENAI_API_KEY"];
    }

    async Task Because()
    {
        var request = Post(_firstToken);
        await _started.Task.WaitAsync(_guard.Token);
        _bridge.Bind(given.an_order.GoneSliceId, NextOrder);
        _nextToken = _bridge.Environment()["OPENAI_API_KEY"];
        _pending = await request;
        _retired = await Post(_firstToken);
        _current = await Post(_nextToken);
        _redacted = BuildRedaction.Patterns.Redact($"{_firstToken} {_nextToken}");
    }

    async Task Destroy()
    {
        _agent.Dispose();
        _guard.Dispose();
        await _bridge.DisposeAsync();
    }

    async Task PauseFirstCall(string path, CancellationToken cancellationToken)
    {
        if (path != FirstChat) return;
        _started.TrySetResult();
        await _paused.Task.WaitAsync(cancellationToken);
    }

    async Task<HttpStatusCode> Post(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_bridge.Url}/v1/chat/completions")
        {
            Content = new StringContent("""{"messages":[{"role":"user","content":"Hi"}]}""", Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var answer = await _agent.SendAsync(request, _guard.Token);
        return answer.StatusCode;
    }

    [Fact] void should_cancel_the_paused_call() => _pending.ShouldEqual(HttpStatusCode.Conflict);
    [Fact] void should_not_accept_the_retired_token() => _retired.ShouldEqual(HttpStatusCode.Unauthorized);
    [Fact] void should_accept_the_current_token() => _current.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_send_only_the_current_call_to_the_next_order() => JsonNode.Parse(_studio.BodiesTo(NextChat).Single())!["orderId"]!.GetValue<string>().ShouldEqual(NextOrder);
    [Fact] void should_keep_both_credentials_out_of_progress_and_outcomes() => _redacted.ShouldEqual($"{BuildRedaction.Mask} {BuildRedaction.Mask}");
}
