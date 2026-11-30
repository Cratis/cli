// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;

namespace Cratis.Cli.for_ChronicleDestination;

sealed class recording_connection : ChronicleCommand<ChronicleSettings>
{
    internal ChronicleConnectionString Destination { get; private set; } = null!;

    internal async Task Connect(ChronicleSettings settings)
    {
        var result = await ExecuteAsync(
            new CommandContext([], Substitute.For<IRemainingArguments>(), "test", null), settings, CancellationToken.None);
        result.ShouldEqual(ExitCodes.Success);
    }

    protected override Task<int> ExecuteConnectedAsync(ChronicleConnectionString connectionString, ChronicleSettings settings, string format, CancellationToken cancellationToken)
    {
        Destination = connectionString;
        return Task.FromResult(ExitCodes.Success);
    }

    protected override Task<int> ExecuteCommandAsync(IServices services, ChronicleSettings settings, string format) => Task.FromResult(ExitCodes.Success);
}
