// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>The exception thrown when an in-place configuration rewrite may have left the file incomplete.</summary>
/// <param name="message">The message naming the file and the protected backup to restore from.</param>
/// <param name="innerException">The failure that interrupted the write.</param>
internal sealed class AiConfigurationIncomplete(string message, Exception innerException) : IOException(message, innerException);
