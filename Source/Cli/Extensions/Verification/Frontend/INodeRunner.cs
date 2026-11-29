// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Extensions.Verification.Frontend;

internal interface INodeRunner
{
    Task<NodeResult> Run(IReadOnlyList<string> arguments, string workspace, CancellationToken cancellationToken);
}
