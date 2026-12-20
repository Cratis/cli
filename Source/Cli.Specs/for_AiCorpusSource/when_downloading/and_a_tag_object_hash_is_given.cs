// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

public class and_a_tag_object_hash_is_given : given.a_repository_with_pinnable_commits
{
    Exception _result;

    void Because() => _result = Catch.Exception(() => AiPluginSource.Fetch(_root, new("spec", new Uri(_repository).AbsoluteUri, _tagObject)));

    [Fact] void should_refuse_the_checkout() => _result.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_say_where_the_checkout_is() => _result.Message.ShouldContain("checkout is at");
    [Fact] void should_name_the_revision_it_reached() => _result.Message.ShouldContain(_commit);
}
