// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli;

/// <summary>
/// Indicates that the command line contains an option not accepted by the selected command.
/// </summary>
/// <param name="option">The unrecognized option.</param>
/// <param name="commandPath">The path of the selected command.</param>
/// <param name="format">The selected error output format.</param>
internal sealed class UnknownOption(string option, string commandPath, string format) : Exception($"Unknown option '{option}'.")
{
    /// <summary>
    /// Gets the path of the selected command.
    /// </summary>
    public string CommandPath { get; } = commandPath;

    /// <summary>
    /// Gets the selected error output format.
    /// </summary>
    public string Format { get; } = format;
}
