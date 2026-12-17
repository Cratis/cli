// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CliInvocation;

[Collection(CliSpecsCollection.Name)]
public class when_invoking_local_usage_analysis : Specification
{
    CliInvocation _invocation;

    void Because() => _invocation = new(["ai", "usage", "--path", "x"]);

    [Fact] void should_be_a_local_analysis() => _invocation.IsLocalAnalysis.ShouldBeTrue();
    [Fact] void should_not_show_update_hints() => _invocation.ShowsUpdateHints().ShouldBeFalse();
    [Fact] void should_not_start_the_ai_update_check() => _invocation.StartsAiUpdateCheck().ShouldBeFalse();
}
