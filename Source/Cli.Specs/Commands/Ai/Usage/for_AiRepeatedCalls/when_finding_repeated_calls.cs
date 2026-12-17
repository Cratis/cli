// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage.for_AiRepeatedCalls;

public class when_finding_repeated_calls : Specification
{
    static readonly (string Tool, string ArgumentsHash) _repeated = ("read", "aaaaaaaaaaaa");
    static readonly (string Tool, string ArgumentsHash) _otherArguments = ("read", "bbbbbbbbbbbb");
    static readonly (string Tool, string ArgumentsHash) _otherTool = ("write", "aaaaaaaaaaaa");
    IReadOnlyList<AiRepeatedCall> _calls;

    void Because() => _calls = AiRepeatedCalls.Find([_repeated, _otherArguments, _repeated, _repeated, _otherTool, _otherTool], 3);

    [Fact] void should_report_calls_repeated_at_the_threshold() => _calls.Single().Count.ShouldEqual(3);
    [Fact] void should_report_the_longest_consecutive_run() => _calls.Single().LongestRun.ShouldEqual(2);
    [Fact] void should_ignore_calls_below_the_threshold() => _calls.Select(call => (call.Tool, call.ArgumentsHash)).ShouldContainOnly(_repeated);
}
