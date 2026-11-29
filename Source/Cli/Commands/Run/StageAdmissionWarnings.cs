// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

internal static class StageAdmissionWarnings
{
    static readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    static readonly HttpClient _client = new(new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true })
    {
        Timeout = TimeSpan.FromSeconds(2), MaxResponseContentBufferSize = 256 * 1024
    };

    internal static async Task<IReadOnlyList<StageRuntimeIssue>> Fetch(Uri endpoint, CancellationToken cancellationToken, HttpClient? client = null)
    {
        try
        {
            var bytes = await (client ?? _client).GetByteArrayAsync(endpoint, cancellationToken);
            var report = JsonSerializer.Deserialize<Report>(bytes, _json);
            if (report is not { Engine: "semantic", Entries: not null }) return [];
            return [.. report.Entries.OfType<Entry>().Where(IsBodyRefusal).Select(entry => new StageRuntimeIssue(entry.Capability!, entry.Artifact!, entry.Details!))];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return []; }
        catch (HttpRequestException) { return []; }
        catch (JsonException) { return []; }
    }

    static bool IsBodyRefusal(Entry entry) => entry.Status == "unsupported" && entry is { Artifact.Length: > 0, Capability.Length: > 0, Details: not null } &&
        (entry.Details.StartsWith("STAGE-ESM-019: ", StringComparison.Ordinal) || entry.Details.StartsWith("STAGE-ESM-021: ", StringComparison.Ordinal));

    sealed record Report(string? Engine, Entry?[]? Entries);
    sealed record Entry(string? Status, string? Artifact, string? Capability, string? Details);
}
