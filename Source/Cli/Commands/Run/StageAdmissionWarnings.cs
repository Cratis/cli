// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

internal static class StageAdmissionWarnings
{
    internal static async Task<IReadOnlyList<StageRuntimeIssue>> Fetch(Uri endpoint, CancellationToken cancellationToken, HttpClient? client = null)
    {
        var entries = await StageAdmissionReport.Read(endpoint, cancellationToken, client);
        return entries is null ? [] : [.. entries.Select(ToWarning).OfType<StageRuntimeIssue>()];
    }

    static StageRuntimeIssue? ToWarning(StageAdmissionEntry entry)
    {
        if (entry.Status != "unsupported" || entry.Capability is not ("Command" or "Projection")) return null;
        var code = entry.Code;
        if (code is not ("STAGE-ESM-019" or "STAGE-ESM-021" or "STAGE-ESM-015" or "STAGE-ESM-022")) return null;
        return new("Body", "model", $"{code}: {BodyKind(entry.Capability)} body refused") { Location = entry.Location };
    }

    static string BodyKind(string capability) => capability switch { "Command" => "Validation", "Projection" => "Reducer", _ => "Sandbox" };
}
