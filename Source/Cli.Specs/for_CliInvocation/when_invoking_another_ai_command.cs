// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CliInvocation;

public class when_invoking_another_ai_command : Specification
{
    CliInvocation _invocation;

    void Because() => _invocation = new(["ai", "status"]);

    [Fact] void should_not_be_a_local_analysis() => _invocation.IsLocalAnalysis.ShouldBeFalse();
}
