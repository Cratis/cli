// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Mime;
using System.Text;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Makes the one command call and the one query call a verification asks for on the running Stage.
/// </summary>
internal static class RunVerificationSmoke
{
    const int BodyLimit = 4096;
    const int NameLimit = 20;
    static readonly TimeSpan _callLimit = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Makes the calls the settings ask for.
    /// </summary>
    /// <param name="api">The Stage API address.</param>
    /// <param name="settings">The run settings naming the calls.</param>
    /// <param name="cancellationToken">A token for the verification budget and interrupts.</param>
    /// <returns>The smoke step.</returns>
    internal static async Task<VerifyStep> Run(string api, RunSettings settings, CancellationToken cancellationToken)
    {
        if (settings.VerifyCommand is null && settings.VerifyQuery is null)
        {
            return VerifyStep.Skip("smoke", "not requested");
        }

        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var routes = await ReadRoutes(client, api, cancellationToken);
        if (routes is null)
        {
            return VerifyStep.Failure("smoke", ExitCodes.ServerError, new("routes-unavailable", "The Stage did not serve /stage/routes"));
        }

        var calls = new List<VerifyCall>();
        if (settings.VerifyCommand is { } command)
        {
            var body = settings.VerifyArguments ?? "{}";
            calls.Add(await Call(client, api, "command", command, routes.Value.Commands, route => new HttpRequestMessage(HttpMethod.Post, route) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) }, cancellationToken));
        }

        if (settings.VerifyQuery is { } query)
        {
            calls.Add(await Call(client, api, "query", query, routes.Value.Queries, route => new HttpRequestMessage(HttpMethod.Get, WithParameters(route, settings.VerifyParameters)), cancellationToken));
        }

        var failed = calls.FirstOrDefault(call => !call.Ok);
        if (failed is null) return new() { Name = "smoke", Calls = calls };

        var message = failed.Error ?? $"{failed.Kind} {failed.Name} did not succeed (HTTP {failed.HttpStatus}){Messages(failed)}";
        return VerifyStep.Failure("smoke", ExitCodes.NotFound, new($"{failed.Kind}-failed", message)) with { Calls = calls };
    }

    internal static string WithParameters(string route, string? parameters)
    {
        var properties = parameters is null ? [] : RunVerifySettings.Object(parameters, scalarOnly: true) ?? [];
        if (properties.Count == 0) return route;
        var query = string.Join('&', properties.Select(property => $"{Uri.EscapeDataString(property.Key)}={Uri.EscapeDataString(Scalar(property.Value))}"));
        return route + (route.Contains('?', StringComparison.Ordinal) ? "&" : "?") + query;
    }

    static string Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Null => string.Empty,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.GetRawText()
    };

    static string Messages(VerifyCall call)
    {
        var messages = (call.ValidationMessages ?? []).Concat(call.ExceptionMessages ?? []).ToArray();
        return messages.Length == 0 ? string.Empty : $": {string.Join("; ", messages)}";
    }

    static async Task<(IReadOnlyDictionary<string, string> Commands, IReadOnlyDictionary<string, string> Queries)?> ReadRoutes(HttpClient client, string api, CancellationToken cancellationToken)
    {
        try
        {
            using var limit = Limited(cancellationToken);
            var text = await client.GetStringAsync($"{api}/stage/routes", limit.Token);
            using var document = JsonDocument.Parse(text);
            return (Names(document.RootElement, "commands"), Names(document.RootElement, "queries"));
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    static Dictionary<string, string> Names(JsonElement root, string group)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(group, out var entries) || entries.ValueKind != JsonValueKind.Object) return names;
        foreach (var entry in entries.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.String) names[entry.Name] = entry.Value.GetString()!;
        }

        return names;
    }

    static CancellationTokenSource Limited(CancellationToken cancellationToken)
    {
        var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_callLimit);
        return limit;
    }

    static async Task<VerifyCall> Call(HttpClient client, string api, string kind, string name, IReadOnlyDictionary<string, string> routes, Func<string, HttpRequestMessage> request, CancellationToken cancellationToken)
    {
        if (!routes.TryGetValue(name, out var route))
        {
            var available = string.Join(", ", routes.Keys.Order(StringComparer.Ordinal).Take(NameLimit));
            var more = routes.Count > NameLimit ? $" (+{routes.Count - NameLimit} more)" : string.Empty;
            return new(kind, name, null, null, false, null, null, null, null, null, $"The Stage has no {kind} named '{name}'. Available: {(available.Length == 0 ? "none" : available)}{more}");
        }

        var path = route.StartsWith('/') ? route : "/" + route;
        try
        {
            using var limit = Limited(cancellationToken);
            using var message = request($"{api}{path}");
            using var response = await client.SendAsync(message, limit.Token);
            var body = await response.Content.ReadAsStringAsync(limit.Token);
            return Describe(kind, name, path, (int)response.StatusCode, body);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            var reason = exception is HttpRequestException ? exception.Message : $"timed out after {_callLimit.TotalSeconds:F0} seconds";
            return new(kind, name, path, null, false, null, null, null, null, null, $"The {kind} call failed: {reason}");
        }
    }

    static VerifyCall Describe(string kind, string name, string route, int status, string body)
    {
        bool? isSuccess = null;
        string[] validation = [];
        string[] exceptions = [];
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                var root = document.RootElement;
                if (root.TryGetProperty("isSuccess", out var flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False) isSuccess = flag.GetBoolean();
                if (root.TryGetProperty("validationResults", out var results) && results.ValueKind == JsonValueKind.Array)
                {
                    validation = [.. results.EnumerateArray().Select(result => result.ValueKind == JsonValueKind.Object && result.TryGetProperty("message", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString()! : null).OfType<string>()];
                }

                if (root.TryGetProperty("exceptionMessages", out var messages) && messages.ValueKind == JsonValueKind.Array)
                {
                    exceptions = [.. messages.EnumerateArray().Where(text => text.ValueKind == JsonValueKind.String).Select(text => text.GetString()!)];
                }
            }
        }
        catch (JsonException)
        {
            // A body that is not JSON is still reported, as text.
        }

        var truncated = body.Length > BodyLimit;
        var ok = status is >= 200 and < 300 && isSuccess != false;
        return new(kind, name, route, status, ok, isSuccess, validation, exceptions, StageDisplay.Text(truncated ? body[..BodyLimit] : body), truncated, null);
    }
}
