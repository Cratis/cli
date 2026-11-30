// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

internal sealed record ScreenplayModelDifferenceSide(string Path, string SourceRevision, bool PersistedIdentities, string? ModelRevision);
