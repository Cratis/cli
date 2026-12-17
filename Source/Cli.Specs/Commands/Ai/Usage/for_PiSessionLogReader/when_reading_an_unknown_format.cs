// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage.for_PiSessionLogReader;

public class when_reading_an_unknown_format : Specification
{
    bool _recognized;

    void Because() => _recognized = new PiSessionLogReader().Recognizes("""{"type":"user","message":{"role":"user","content":"fixture"}}""");

    [Fact] void should_not_recognize_a_non_pi_first_line() => _recognized.ShouldBeFalse();
}
