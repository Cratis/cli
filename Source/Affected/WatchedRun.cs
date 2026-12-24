// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected;

/// <summary>
/// A test run that is started through another command, such as a coverage collector, and watched for hanging spec classes.
/// </summary>
/// <param name="Assembly">The built assembly.</param>
/// <param name="Arguments">The filter arguments.</param>
/// <param name="Wrap">Turns the test command into the command to start.</param>
/// <param name="WorkingDirectory">Where the command starts.</param>
public record WatchedRun(TestAssembly Assembly, IReadOnlyList<string> Arguments, Func<IReadOnlyList<string>, IReadOnlyList<string>> Wrap, string WorkingDirectory);
