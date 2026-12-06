// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;

namespace Cratis.Cli.Commands.Build;

/// <summary>Bounds body buffering and concurrent POST work for one loopback bridge.</summary>
/// <param name="maximumBytes">Maximum encoded request body size.</param>
/// <param name="concurrentRequests">Maximum number of admitted POSTs.</param>
/// <param name="readDeadline">Time to finish reading the body.</param>
/// <param name="clock">Time source for the deadlines.</param>
/// <param name="writeDeadline">Time to take the write lock and hand a message to the server.</param>
/// <param name="responseDeadline">Time for the server to answer a request.</param>
internal sealed class BridgeRequestBodies(
    int maximumBytes = BridgeRequestBodies.MaximumBodyBytes,
    int concurrentRequests = BridgeRequestBodies.MaximumConcurrentRequests,
    TimeSpan? readDeadline = null,
    TimeProvider? clock = null,
    TimeSpan? writeDeadline = null,
    TimeSpan? responseDeadline = null)
{
    /// <summary>Matches Kestrel's default MaxRequestBodySize: a memory bound, not a protocol limit.</summary>
    internal const int MaximumBodyBytes = 30_000_000;

    /// <summary>Maximum number of concurrent admitted POSTs per bridge.</summary>
    internal const int MaximumConcurrentRequests = 32;

    /// <summary>Maximum time to finish reading a request body.</summary>
    internal static readonly TimeSpan ReadDeadline = TimeSpan.FromMinutes(2);

    /// <summary>Maximum time to take the write lock and hand a message to the server.</summary>
    internal static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Maximum time for the server to answer a request; tool calls can run long, so this is generous.</summary>
    internal static readonly TimeSpan ResponseTimeout = TimeSpan.FromMinutes(10);

    readonly Lock _admissions = new();
    int _available = concurrentRequests;

    internal TimeSpan WriteDeadline => writeDeadline ?? WriteTimeout;

    internal TimeSpan ResponseDeadline => responseDeadline ?? ResponseTimeout;

    internal TimeProvider Clock => clock ?? TimeProvider.System;

    internal static void Refuse(HttpListenerResponse response, HttpStatusCode status)
    {
        response.StatusCode = (int)status;
        response.KeepAlive = false;
    }

    internal async Task Run(HttpListenerContext context, Func<string, Task> forward, CancellationToken cancellationToken)
    {
        if (!TryAdmit())
        {
            Refuse(context.Response, HttpStatusCode.ServiceUnavailable);
            return;
        }

        try
        {
            var (status, body) = await Read(context.Request, cancellationToken);
            if (body is null)
            {
                Refuse(context.Response, status);
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            await forward(body);
        }
        finally
        {
            lock (_admissions)
            {
                ++_available;
            }
        }
    }

    bool TryAdmit()
    {
        lock (_admissions)
        {
            if (_available == 0) return false;
            --_available;
            return true;
        }
    }

    async Task<(HttpStatusCode Status, string? Body)> Read(HttpListenerRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength64 > maximumBytes) return (HttpStatusCode.RequestEntityTooLarge, null);

        using var deadline = new CancellationTokenSource(readDeadline ?? ReadDeadline, clock ?? TimeProvider.System);
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken);
        try
        {
            var body = await Consume(request.InputStream, reading.Token);
            return body is null ? (HttpStatusCode.RequestEntityTooLarge, null) : (HttpStatusCode.OK, body);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (HttpStatusCode.RequestTimeout, null);
        }
    }

    async Task<string?> Consume(Stream input, CancellationToken reading)
    {
        await using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            // Probe at most one byte past the limit. Some HttpListener streams do not cancel a pending read.
            var length = (int)Math.Min(buffer.Length, maximumBytes - bytes.Length + 1);
            var count = await input.ReadAsync(buffer.AsMemory(0, length), reading).AsTask().WaitAsync(reading);
            reading.ThrowIfCancellationRequested();
            if (count == 0) break;
            if (bytes.Length + count > maximumBytes) return null;
            await bytes.WriteAsync(buffer.AsMemory(0, count), reading);
        }

        bytes.Position = 0;
        using var reader = new StreamReader(bytes, Encoding.UTF8);
        return await reader.ReadToEndAsync(reading);
    }
}
