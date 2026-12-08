// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// One entry of the Stage's semantic admission report.
/// </summary>
/// <param name="Status">The admission status, for example admitted or unsupported.</param>
/// <param name="Artifact">The artifact reference.</param>
/// <param name="Capability">The capability the entry is about.</param>
/// <param name="Details">The Stage's explanation, usually prefixed with its code.</param>
/// <param name="Location">Where in the model's source the entry points, when it does.</param>
/// <param name="Kind">The kind of artifact, when the Stage reports one.</param>
internal sealed record StageAdmissionEntry(string? Status, string? Artifact, string? Capability, string? Details, StageBodyLocation? Location, string? Kind = null)
{
    internal bool IsUnsupported => string.Equals(Status, "unsupported", StringComparison.Ordinal);

    internal string? Code => Details?.Split(':', 2)[0];
}

/// <summary>
/// Reads the Stage's `/stage/semantic/admission` report.
/// </summary>
internal static class StageAdmissionReport
{
    static readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    static readonly HttpClient _client = new(new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true })
    {
        Timeout = TimeSpan.FromSeconds(2), MaxResponseContentBufferSize = 256 * 1024
    };

    /// <summary>
    /// Reads the admission report of a semantic Stage.
    /// </summary>
    /// <param name="endpoint">The admission endpoint.</param>
    /// <param name="cancellationToken">A token for canceling the read.</param>
    /// <param name="client">The client to read with, or null for the shared one.</param>
    /// <returns>The report's entries, or null when it cannot be read. An unreadable report never means admitted.</returns>
    internal static async Task<IReadOnlyList<StageAdmissionEntry>?> Read(Uri endpoint, CancellationToken cancellationToken, HttpClient? client = null)
    {
        try
        {
            var bytes = await (client ?? _client).GetByteArrayAsync(endpoint, cancellationToken);
            return Parse(bytes);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return null; }
        catch (HttpRequestException) { return null; }
    }

    /// <summary>
    /// Parses an admission report.
    /// </summary>
    /// <param name="bytes">The response body.</param>
    /// <returns>The report's entries, or null when the body is not a semantic admission report.</returns>
    internal static IReadOnlyList<StageAdmissionEntry>? Parse(byte[] bytes)
    {
        try
        {
            var report = JsonSerializer.Deserialize<Report>(bytes, _json);
            if (report is not { Engine: "semantic", Entries: not null }) return null;
            return [.. report.Entries.OfType<StageAdmissionEntry>()];
        }
        catch (JsonException) { return null; }
    }

    sealed record Report(string? Engine, StageAdmissionEntry?[]? Entries);
}
