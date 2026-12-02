// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Chronicle.Observers;

/// <summary>
/// Settings for clearing the quarantine of a single failed partition.
/// </summary>
public class ClearPartitionQuarantineSettings : PartitionCommandSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether to skip the immediate retry and leave the partition to its normal retry schedule.
    /// </summary>
    [CommandOption("--no-retry")]
    [Description("Clear the quarantine and reset the retry budget without retrying immediately; the partition is retried on its normal retry schedule")]
    public bool NoRetry { get; set; }
}
