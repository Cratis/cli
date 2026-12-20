// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

public class and_an_unknown_commit_is_given : given.a_repository_with_pinnable_commits
{
    Exception _result;

    void Because() => _result = Catch.Exception(() => AiPluginSource.Fetch(_root, new("spec", new Uri(_repository).AbsoluteUri, new string('a', 40))));

    [Fact] void should_refuse_the_download() => _result.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_say_the_commit_could_not_be_fetched() => _result.Message.ShouldContain("Could not fetch commit");
}
