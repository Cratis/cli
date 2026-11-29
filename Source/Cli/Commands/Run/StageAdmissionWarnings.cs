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
            return [.. report.Entries.OfType<Entry>().Select(ToWarning).OfType<StageRuntimeIssue>()];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return []; }
        catch (HttpRequestException) { return []; }
        catch (JsonException) { return []; }
    }

    internal static StageRuntimeIssue? BodyIssue(string capability, string? details, StageBodyLocation? location)
    {
        var code = details?.Split(':', 2)[0];
        if (code is not ("STAGE-ESM-019" or "STAGE-ESM-021" or "STAGE-ESM-015" or "STAGE-ESM-022")) return null;
        return new("Body", "model", $"{code}: {BodyKind(capability)} body refused") { Location = location };
    }

    static StageRuntimeIssue? ToWarning(Entry entry)
    {
        if (entry.Status != "unsupported" || entry.Capability is not ("Command" or "Projection")) return null;
        return BodyIssue(entry.Capability, entry.Details, entry.Location);
    }

    static string BodyKind(string capability) => capability switch { "Command" => "Validation", "Projection" => "Reducer", _ => "Sandbox" };

    sealed record Report(string? Engine, Entry?[]? Entries);
    sealed record Entry(string? Status, string? Artifact, string? Capability, string? Details, StageBodyLocation? Location);
}
