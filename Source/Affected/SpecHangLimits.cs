// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected;

/// <summary>
/// The inactivity limits for a running spec class.
/// </summary>
/// <param name="Warning">How long to wait for class progress before warning once.</param>
/// <param name="Failure">How long to wait for class progress before stopping the run.</param>
public sealed record SpecHangLimits(TimeSpan Warning, TimeSpan Failure);
