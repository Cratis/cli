// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;

namespace Cratis.Cli.Commands.Run;

internal static class StageRestart
{
    static readonly SearchValues<char> _hex = SearchValues.Create("0123456789abcdef");

    internal static async Task<bool> Prepare(RunCommand.RunLaunch launch, string projectRoot, CancellationToken cancellationToken)
    {
        var project = StageProjectPath.Resolve(projectRoot);
        var restarts = await FindRestarts(launch, project, cancellationToken);
        if (restarts is null) return false;

        foreach (var run in restarts)
        {
            if (cancellationToken.IsCancellationRequested) return true;
            if (!await Stop(run, project!, launch.Format)) return false;
        }

        return true;
    }

    static async Task<IReadOnlyList<MountedRun>?> FindRestarts(RunCommand.RunLaunch launch, string? project, CancellationToken cancellationToken)
    {
        using var inspection = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        inspection.CancelAfter(TimeSpan.FromSeconds(2));
        var candidates = await FindCandidates(launch, inspection.Token);
        var restarts = new List<MountedRun>();
        foreach (var candidate in candidates)
        {
            if (cancellationToken.IsCancellationRequested) return [];
            var source = await InspectSource(candidate.Id, inspection.Token);
            if (cancellationToken.IsCancellationRequested) return [];
            if (StageProjectPath.Same(project, source is null ? null : StageProjectPath.Resolve(source)))
            {
                restarts.Add(candidate);
            }
            else if (candidate.OccupiedPort is { } port)
            {
                ReportConflict(candidate.Name, port, source, launch.Format);
                return null;
            }
        }

        return restarts;
    }

    static async Task<bool> Stop(MountedRun run, string project, string format)
    {
        if (format == OutputFormats.Table || format == OutputFormats.Plain)
        {
            AnsiConsole.WriteLine($"Stopping the existing run from {StageDisplay.Text(project)} and restarting");
        }

        // Use the inspected ID rather than a reusable name. A concurrent replacement must not be stopped.
        if (await StageSandboxes.WithStopProgress(format, () => StageSandboxes.StopById(run.Id, StageSandboxes.DefaultStopTimeout))) return true;
        ReportConflict(run.Name, run.OccupiedPort, project, format);
        return false;
    }

    static async Task<IReadOnlyList<MountedRun>> FindCandidates(RunCommand.RunLaunch launch, CancellationToken cancellationToken)
    {
        var result = await DockerCli.Query(StageContainer.BuildRestartCandidatesArguments(), TimeSpan.FromSeconds(2), cancellationToken);
        if (!result.Succeeded) return [];
        var address = launch.Stack?.Stage.PublishAddress ?? (launch.Settings.AllowRemote ? "0.0.0.0" : "127.0.0.1");
        return [.. result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Split('\t'))
            .Where(Owned)
            .Select(fields => new MountedRun(fields[0], fields[1], OccupiedPort(fields[4], launch.Settings, address)))];
    }

    static bool Owned(string[] fields)
    {
        if (fields.Length != 5) return false;
        var (name, id, operation, image) = (fields[0], fields[1], fields[2], fields[3]);

        // Before operation labels (also absent on attached runs), the generated name and Stage image identify a run.
        return HasGeneratedName(name)
            && id.Length == 64 && !id.AsSpan().ContainsAnyExcept(_hex)
            && image.StartsWith($"{StageContainer.Image}:", StringComparison.Ordinal)
            && HasKnownOperation(operation);
    }

    static bool HasKnownOperation(string encoded) => encoded == "\"\"" ||
        (encoded.Length == 34 && encoded[0] == '"' && encoded[^1] == '"' && Guid.TryParseExact(encoded.AsSpan(1, 32), "N", out _));

    static bool HasGeneratedName(string name) => name.Length == StageContainer.NamePrefix.Length + 8
        && name.StartsWith(StageContainer.NamePrefix, StringComparison.Ordinal)
        && !name.AsSpan(StageContainer.NamePrefix.Length).ContainsAnyExcept(_hex);

    static int? OccupiedPort(string ports, RunSettings settings, string address) => ports
        .Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(binding => PublishedTcpPort(binding, address))
        .FirstOrDefault(port => port == settings.Port || port == settings.WorkbenchPort);

    static int? PublishedTcpPort(string binding, string address)
    {
        var arrow = binding.IndexOf("->", StringComparison.Ordinal);
        if (arrow < 0 || !binding.EndsWith("/tcp", StringComparison.Ordinal)) return null;
        var host = binding.AsSpan(0, arrow);
        var colon = host.LastIndexOf(':');
        if (colon < 0 || !Overlaps(host[..colon], address)) return null;
        return int.TryParse(host[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var port) ? port : null;
    }

    static bool Overlaps(ReadOnlySpan<char> published, string address) =>
        address == "0.0.0.0" || published.SequenceEqual("0.0.0.0".AsSpan()) || published.SequenceEqual(address.AsSpan());

    static async Task<string?> InspectSource(string id, CancellationToken cancellationToken)
    {
        var result = await DockerCli.Query(StageContainer.BuildModelSourceArguments(id, encode: true), TimeSpan.FromSeconds(2), cancellationToken);
        if (!result.Succeeded || string.IsNullOrWhiteSpace(result.Output)) return null;
        try
        {
            // The template emits one JSON string per mount. Multiple matches are ambiguous, not a project identity.
            using var source = JsonDocument.Parse(result.Output);
            return source.RootElement.ValueKind == JsonValueKind.String ? source.RootElement.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static void ReportConflict(string name, int? port, string? source, string format)
    {
        var error = port is { } occupied ? StageStartup.OccupiedPort(occupied.ToString(CultureInfo.InvariantCulture)) : $"Could not stop Stage run {name}";
        var path = string.IsNullOrEmpty(source) ? string.Empty : $" (mounted from {StageDisplay.Text(source)})";
        OutputFormatter.WriteError(format, $"{error}. Stage run {name}{path} is still running", $"Run 'cratis stop {name}' before trying again", ExitCodes.ServerErrorCode);
    }

    sealed record MountedRun(string Name, string Id, int? OccupiedPort);
}
