// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Build;

namespace Cratis.Cli.Commands.Studio;

/// <summary>A per-prompt admission capability. Ending a prompt invalidates even a request still acquiring its token.</summary>
internal sealed class StudioAgentAdmission
{
    static readonly HashSet<string> _protocol = ["initialize", "notifications/initialized", "tools/list", "ping"];
    object? _prompt;

    internal void Begin(bool writable) => Volatile.Write(ref _prompt, writable ? new object() : null);

    internal Func<bool> Admit(JsonObject rpc)
    {
        var method = rpc["method"]?.ToString();
        if (method is not null && _protocol.Contains(method)) return () => true;
        if (method != "tools/call" || rpc["params"] is not JsonObject parameters) return () => false;
        var name = parameters["name"]?.ToString();
        if (name is null) return () => false;
        if (BuildSessionTools.StudioReadOnlyTools.Contains(name, StringComparer.Ordinal)) return () => true;
        var permit = Volatile.Read(ref _prompt);
        return () => permit is not null && ReferenceEquals(permit, Volatile.Read(ref _prompt));
    }
}
