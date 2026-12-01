// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// What a bounded Docker call produced.
/// </summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="Output">What Docker wrote to standard output.</param>
/// <param name="Error">What Docker wrote to standard error, or why it did not run.</param>
public record DockerResult(DockerOutcome Outcome, string Output, string Error)
{
    /// <summary>
    /// Gets a value indicating whether Docker ran and succeeded.
    /// </summary>
    public bool Succeeded => Outcome == DockerOutcome.Succeeded;
}
