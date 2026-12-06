// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Build;

/// <summary>Turns a wait cancelled by its deadline into a timeout, leaving cancellation from elsewhere alone.</summary>
internal static class DeadlineExtensions
{
    internal static async Task WithDeadline(this Task task, CancellationTokenSource timer)
    {
        try
        {
            await task;
        }
        catch (OperationCanceledException) when (timer.IsCancellationRequested)
        {
            throw new TimeoutException("The MCP server did not respond in time.");
        }
    }

    internal static async Task<T> WithDeadline<T>(this Task<T> task, CancellationTokenSource timer)
    {
        try
        {
            return await task;
        }
        catch (OperationCanceledException) when (timer.IsCancellationRequested)
        {
            throw new TimeoutException("The MCP server did not respond in time.");
        }
    }
}
