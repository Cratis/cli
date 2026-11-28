// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Best-effort server cancellation on the exact authenticated session that received the request.</summary>
internal static class StudioCancellation
{
    internal static Func<Task> Capture(HttpClient http, HttpRequestMessage original, JsonNode upstreamId)
    {
        var message = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/cancelled", ["params"] = new JsonObject { ["requestId"] = upstreamId.DeepClone() } };
        var uri = original.RequestUri;
        var headers = original.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray());
        var body = message.ToJsonString();
        return () => Notify(http, uri, headers, body);
    }

    static async Task Notify(HttpClient http, Uri? uri, Dictionary<string, string[]> headers, string body)
    {
        using var notice = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        foreach (var header in headers) notice.Headers.Add(header.Key, header.Value);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            using var response = await http.SendAsync(notice, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            // Cancellation cannot guarantee rollback. Never retry a notification on another session.
        }
    }
}
