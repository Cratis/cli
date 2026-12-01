// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// How a bounded Docker call ended.
/// </summary>
public enum DockerOutcome
{
    /// <summary>Docker ran and exited with status zero.</summary>
    Succeeded,

    /// <summary>Docker ran and failed, or did not finish in time.</summary>
    Failed,

    /// <summary>Docker could not be started at all.</summary>
    Unavailable
}
