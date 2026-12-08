// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_kept_scaffold_edits_are_checked : given.a_customized_application
{
    ArtifactPublicationCheckResult _kept = null!;
    ArtifactPublicationCheckResult _refused = null!;
    string[] _before = [];
    string[] _after = [];

    void Establish()
    {
        Edit("Program.cs", UserProgram);
        ChangeModel();
        _before = Snapshot();
    }

    async Task Because()
    {
        _kept = await Check(true);
        _refused = await Check(false);
        _after = Snapshot();
    }

    [Fact] void should_not_refuse_with_the_flag() => _kept.Refused.ShouldEqual(0);
    [Fact] void should_report_the_kept_verdict() => _kept.Receipt.Kept!.Select(_ => _.Path).ShouldContainOnly(["Program.cs"]);
    [Fact] void should_not_give_guidance_with_the_flag() => _kept.Guidance.ShouldBeNull();
    [Fact] void should_refuse_without_the_flag_with_guidance() => (_refused.Refused, _refused.Guidance is not null).ShouldEqual((1, true));
    [Fact] void should_write_nothing() => _after.ShouldContainOnly(_before);
}
