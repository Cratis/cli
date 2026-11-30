// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;

namespace Cratis.Cli.Commands.Screenplay;

internal sealed record ScreenplayModelDifference(ScreenplayModelDifferenceSide Before, ScreenplayModelDifferenceSide After, ModelDifference Difference);
