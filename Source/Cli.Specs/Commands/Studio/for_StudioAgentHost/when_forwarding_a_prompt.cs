// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioAgentHost;

public class when_forwarding_a_prompt
{
    const string Mutation = """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"studio_perform_command","arguments":{}}}""";
    const string Marker = "fixture-access-marker";

    [Fact]
    public void the_unix_socket_should_fit_even_when_the_users_temp_directory_is_long()
    {
        if (OperatingSystem.IsWindows()) return;
        var address = StudioAgentPipe.Address(Guid.NewGuid());
        Path.IsPathFullyQualified(address).ShouldBeTrue();
        Encoding.UTF8.GetByteCount(address).ShouldBeLessThan(104);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_enforce_live_prompt_permission_on_the_agent_transport(bool acpHttp)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        var server = new an_oauth_server(_ => an_oauth_server.Json("""{"jsonrpc":"2.0","id":1,"result":{}}"""));
        using var upstream = new HttpClient(server);
        var client = new StudioMcpClient(upstream, new Uri(an_oauth_server.Binding.Resource), (_, _) => Task.FromResult(Marker));
        var admission = new StudioAgentAdmission();
        var pipe = new StudioAgentPipe(new StudioAgentRpc(client, admission).Dispatch);
        var session = Build.given.a_session.With(false);
        var inner = Substitute.For<IBuildAgent>();
        await using var host = new StudioAgentHost(inner, pipe, admission, session);
        var binary = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Cratis.Cli.exe" : "Cratis.Cli");
        string[] arguments = ["studio", "_bridge", "--pipe", pipe.Id.ToString("N")];
        if (acpHttp)
        {
            await using var bridge = McpHttpBridge.Start(binary, arguments, AppContext.BaseDirectory);
            var tool = bridge.Describe(session.Tools[^1]);
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tool.BearerToken);
            await Exercise(async () =>
            {
                using var body = new StringContent(Mutation, Encoding.UTF8, "application/json");
                using var response = await http.PostAsync(tool.Url, body, token);
                return await response.Content.ReadAsStringAsync(token);
            });
        }
        else
        {
            var start = new ProcessStartInfo(binary) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            start.Environment["PATH"] = Path.Combine(AppContext.BaseDirectory, "untrusted-agent-bin");
            using var process = Process.Start(start)!;
            try
            {
                await Exercise(async () =>
                {
                    await process.StandardInput.WriteLineAsync(Mutation);
                    await process.StandardInput.FlushAsync();
                    return (await process.StandardOutput.ReadLineAsync(token))!;
                });
            }
            finally
            {
                process.StandardInput.Close();
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(token);
            }
        }

        async Task Exercise(Func<Task<string>> call)
        {
            JsonNode? response = null;
            inner.Prompt(Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), token).Returns(async _ =>
            {
                response = JsonNode.Parse(await call());
                return new BuildAgentReply("", true, null);
            });
            await host.Prompt("", new Dictionary<string, string>(), token);
            response!["error"].ShouldNotBeNull();
            server.Requests.ShouldEqual(0);
            session.MayChangeTools = true;
            await host.Prompt("", new Dictionary<string, string>(), token);
            response!["result"].ShouldNotBeNull();
            server.Requests.ShouldEqual(1);
            JsonNode.Parse(await call())!["error"].ShouldNotBeNull();
            server.Requests.ShouldEqual(1);
        }
    }

    [Fact]
    public async Task should_process_another_request_and_cancel_the_matching_inflight_call()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var pipe = new StudioAgentPipe(async (request, ct) =>
        {
            if (request["id"]!.ToString() == "1")
            {
                started.SetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                finally
                {
                    cancelled.SetResult();
                }
            }
            return new JsonObject { ["id"] = request["id"]!.DeepClone(), ["result"] = new JsonObject() };
        });
        var binary = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Cratis.Cli.exe" : "Cratis.Cli");
        var start = new ProcessStartInfo(binary) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
        foreach (var arg in new[] { "studio", "_bridge", "--pipe", pipe.Id.ToString("N") }) start.ArgumentList.Add(arg);
        using var child = Process.Start(start)!;
        try
        {
            await child.StandardInput.WriteLineAsync("""{"method":"tools/call","id":1}""");
            await started.Task.WaitAsync(token);
            await child.StandardInput.WriteLineAsync("""{"method":"ping","id":2}""");
            var reply = await child.StandardOutput.ReadLineAsync(token);
            JsonNode.Parse(reply!)!["id"]!.GetValue<int>().ShouldEqual(2);
            cancelled.Task.IsCompleted.ShouldBeFalse();
            await child.StandardInput.WriteLineAsync("""{"method":"notifications/cancelled","params":{"requestId":1}}""");
            await cancelled.Task.WaitAsync(token);
        }
        finally
        {
            child.StandardInput.Close();
            if (!child.HasExited) child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync(token);
        }
    }

    [Theory]
    [InlineData("error")]
    [InlineData("result")]
    public async Task should_preserve_results_but_not_remote_diagnostics(string field)
    {
        var server = new an_oauth_server(_ => an_oauth_server.Json(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, [field] = new JsonObject { ["message"] = Marker } }.ToJsonString()));
        using var http = new HttpClient(server);
        var gate = new StudioAgentAdmission();
        gate.Begin(true);
        var rpc = new StudioAgentRpc(new StudioMcpClient(http, new Uri(an_oauth_server.Binding.Resource), (_, _) => Task.FromResult(Marker)), gate);
        var answer = await rpc.Dispatch(JsonNode.Parse(Mutation)!.AsObject(), CancellationToken.None);
        if (field == "result")
        {
            answer!["result"]!["message"]!.ToString().ShouldEqual(Marker);
        }
        else
        {
            answer!["error"].ShouldNotBeNull();
            answer.ToJsonString().ShouldNotContain(Marker);
        }
    }
}
