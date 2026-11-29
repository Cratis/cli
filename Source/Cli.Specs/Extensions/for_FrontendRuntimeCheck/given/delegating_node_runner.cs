// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification.Frontend;

namespace Cratis.Cli.Extensions.for_FrontendRuntimeCheck.given;

sealed class delegating_node_runner(NodeResult probe, Func<CancellationToken, Task<NodeResult>>? run = null) : INodeRunner
{
    public string? Workspace { get; private set; }

    public Task<NodeResult> Run(IReadOnlyList<string> arguments, string workspace, CancellationToken cancellationToken)
    {
        Workspace = workspace;
        return string.Equals(arguments[0], "--version", StringComparison.Ordinal)
            ? Task.FromResult(probe)
            : (run ?? throw new InvalidOperationException("The frontend should not have run."))(cancellationToken);
    }
}
