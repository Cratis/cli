// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewCommandArguments.when_partitioning;

[Collection(nameof(CapturedArgumentsCollection))]
public class and_the_separator_is_passed : Specification
{
    string[]? _forwarded;

    void Because() => _forwarded = NewCommandArguments.Partition(["cratis", "--SkipTests", "--", "--Framework", "net10.0", "--language", "fsharp"]);

    [Fact] void should_forward_only_what_precedes_it() => _forwarded.ShouldContainOnly(["cratis"]);

    [Fact]
    void should_capture_everything_after_it_without_the_separator() =>
        NewCommandArguments.Captured.ShouldContainOnly(["--SkipTests", "--Framework", "net10.0", "--language", "fsharp"]);
}
