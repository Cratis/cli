// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification.Frontend;

namespace Cratis.Cli.Extensions.for_FrontendRuntimeCheck.given;

sealed class unused_harness : IFrontendHarness
{
    public Task Extract(string destination, CancellationToken cancellationToken) => Task.CompletedTask;
}
