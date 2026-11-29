// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunSourceLocation;

public class when_translating_a_refusal : Specification
{
    [Theory]
    [InlineData(false, false, "Billing.play", "Billing.play")]
    [InlineData(false, false, "sub/Billing.play", "sub/Billing.play")]
    [InlineData(false, true, "model/sub/Billing.play", "sub/Billing.play")]
    [InlineData(true, true, "model/input.play", "Original.play")]
    [InlineData(true, false, "input.play", "Original.play")]
    void should_report_the_original_host_location(bool file, bool seeded, string display, string original)
    {
        var root = Directory.GetCurrentDirectory();
        var mount = new RunSourceLocation(file ? new FileInfo(Path.Combine(root, "Original.play")) : new DirectoryInfo(root), seeded);
        var result = mount.Translate(new("Command", "owner", $"STAGE-ESM-019: {display}:7: CS0029"));
        result.Details.ShouldEqual($"STAGE-ESM-019: {Path.GetFullPath(original, root)}:7: CS0029");
    }

    [Theory]
    [InlineData("cratis-sample-data.play:1: generated", true)]
    [InlineData("model/../escape.play:2: invalid", true)]
    [InlineData("/root.play:1: rooted", false)]
    [InlineData("C:/root.play:1: rooted", false)]
    [InlineData("Billing.play:x: malformed", false)]
    [InlineData("CS0029", false)]
    void should_preserve_unmapped_details(string suffix, bool seeded)
    {
        var issue = new StageRuntimeIssue("Command", "owner", $"STAGE-ESM-019: {suffix}");
        new RunSourceLocation(new DirectoryInfo("."), seeded).Translate(issue).ShouldEqual(issue);
    }
}
