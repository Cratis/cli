// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected;

/// <summary>
/// How a watched run ended.
/// </summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Hung">Whether the run was stopped because a spec class made no progress.</param>
public record WatchedRunResult(int ExitCode, bool Hung);
