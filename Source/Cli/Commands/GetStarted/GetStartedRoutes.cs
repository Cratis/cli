// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.GetStarted;

/// <summary>
/// The commands that start each route into the CLI.
/// </summary>
/// <param name="Model">The command that starts modeling an application.</param>
/// <param name="Run">The command that runs a model.</param>
/// <param name="Chronicle">The command that starts exploring Chronicle.</param>
internal sealed record GetStartedRoutes(string Model, string Run, string Chronicle);
