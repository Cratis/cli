// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Tracks the one container a single <c language="csharp">docker run</c> creates, by the identifier Docker gave it
/// rather than by name, so abandoning that start can only ever remove what it created.
/// </summary>
/// <remarks>
/// The start is given a <c language="csharp">--cidfile</c>, which Docker writes as soon as the container exists, and a
/// label unique to the start, which finds a container whose creation was still in flight when the client was killed.
/// </remarks>
public sealed class StageOwnership : IDisposable
{
    readonly string _name;
    readonly string _operation = Guid.NewGuid().ToString("N");
    readonly string? _idFile;
    string? _id;
    bool _settled;

    StageOwnership(string name, IReadOnlyList<string> arguments, bool tracked)
    {
        _name = name;
        if (tracked)
        {
            _idFile = Path.Combine(Path.GetTempPath(), $"cratis-stage-{_operation}.cid");
            Arguments = [arguments[0], "--cidfile", _idFile, "--label", $"{StageContainer.OperationLabel}={_operation}", .. arguments.Skip(1)];
        }
        else
        {
            Arguments = arguments;
        }
    }

    /// <summary>
    /// Gets the arguments to start Docker with, extended so the container it creates can be identified.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>
    /// How long confirming removal may take in total. It is its own budget, independent of the cancelled start.
    /// </summary>
    internal static TimeSpan CleanupTimeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long a creation that was in flight is given to show up before it is treated as never having happened.
    /// </summary>
    internal static TimeSpan SettleTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Prepares the tracking for one start.
    /// </summary>
    /// <param name="name">The name the container is given.</param>
    /// <param name="arguments">The arguments of the start; only a <c language="csharp">run</c> can be tracked.</param>
    /// <returns>The ownership.</returns>
    public static StageOwnership For(string name, IReadOnlyList<string> arguments) =>
        new(name, arguments, arguments.Count > 0 && arguments[0] == "run");

    /// <summary>
    /// Reads the identifier of the container this start created.
    /// </summary>
    /// <returns>The identifier, or null when Docker has not reported one.</returns>
    public string? ReadId()
    {
        if (_id is not null || _idFile is null) return _id;
        try
        {
            var text = File.Exists(_idFile) ? File.ReadAllText(_idFile).Trim() : string.Empty;
            _id = text.Length == 0 ? null : text;
        }
        catch (IOException)
        {
            // Being written; asked again.
        }

        return _id;
    }

    /// <summary>
    /// Stops the client, settles whether a container was created and removes exactly that one, confirming it is gone.
    /// </summary>
    /// <param name="create">The Docker client of the start.</param>
    /// <returns>True when nothing was left behind (or the start was not one that can be tracked), proven by a successful query; false when that could not be shown, which has then been reported.</returns>
    public async Task<bool> Abandon(Process create)
    {
        if (_idFile is null)
        {
            if (!create.HasExited) create.Kill(true);
            create.Dispose();
            return true;
        }

        var creationPending = !create.HasExited;
        if (creationPending) create.Kill(true);
        create.Dispose();

        var started = Stopwatch.GetTimestamp();
        var id = await Resolve(creationPending, started);
        if (id is null) return _settled || Unidentified();
        return await RemoveConfirmed(id, started) || Unresolved(id, "it could not be confirmed removed");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            if (_idFile is not null && File.Exists(_idFile)) File.Delete(_idFile);
        }
        catch (IOException)
        {
            // A temporary file; nothing depends on it.
        }
    }

    static TimeSpan Remaining(long started, TimeSpan within) => within - Stopwatch.GetElapsedTime(started);

    static async Task<bool> RemoveConfirmed(string id, long started)
    {
        while (Remaining(started, CleanupTimeout) > TimeSpan.Zero)
        {
            await DockerCli.Query(StageContainer.BuildRemoveArguments(id), Remaining(started, CleanupTimeout));
            var exists = await DockerCli.Query(StageContainer.BuildExistsArguments(id), Remaining(started, CleanupTimeout));
            if (exists.Succeeded && string.IsNullOrWhiteSpace(exists.Output)) return true;

            var pause = Remaining(started, CleanupTimeout);
            if (pause > TimeSpan.Zero) await Task.Delay(pause < StageReadiness.PollInterval ? pause : StageReadiness.PollInterval, CancellationToken.None);
        }

        return false;
    }

    bool Unresolved(string identity, string reason)
    {
        Console.Error.WriteLine($"Stage container {identity} (name {_name}): {reason}. Run 'docker rm -f {identity}' and check 'docker ps -a'.");
        return false;
    }

    bool Unidentified()
    {
        Console.Error.WriteLine($"Stage container for '{_name}': its creation could not be ruled out. Find it with 'docker ps -a --no-trunc --filter label={StageContainer.OperationLabel}={_operation}' and remove it by id.");
        return false;
    }

    async Task<string?> Resolve(bool creationPending, long started)
    {
        // A client that had already finished has resolved its creation; one that was killed may have left Docker still creating.
        var settle = creationPending ? SettleTimeout : TimeSpan.Zero;
        while (true)
        {
            var id = ReadId();
            if (id is not null) return id;

            var found = await DockerCli.Query(StageContainer.BuildFindByOperationArguments(_operation), Remaining(started, CleanupTimeout));
            if (found.Succeeded)
            {
                var first = found.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
                if (first is not null) return _id = first;
                if (Stopwatch.GetElapsedTime(started) >= settle)
                {
                    _settled = true;
                    return null;
                }
            }
            else if (Remaining(started, CleanupTimeout) <= TimeSpan.Zero || Stopwatch.GetElapsedTime(started) >= settle + SettleTimeout)
            {
                return null;
            }

            await Task.Delay(StageReadiness.PollInterval, CancellationToken.None);
        }
    }
}
