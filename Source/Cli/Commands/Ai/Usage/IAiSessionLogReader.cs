// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

internal interface IAiSessionLogReader
{
    string Harness { get; }

    bool Recognizes(string firstLine);

    AiSessionRecord Read(string fileName, string firstLine, IEnumerable<string> remainingLines, AiUsageRedaction redaction, int repeatThreshold);
}
