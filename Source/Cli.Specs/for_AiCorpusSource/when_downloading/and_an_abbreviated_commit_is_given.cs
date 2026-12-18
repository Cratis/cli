// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

public class and_an_abbreviated_commit_is_given : given.a_repository_with_pinnable_commits
{
    string _abbreviated;
    AiCorpus _checkout;

    void Establish()
    {
        // A branch named like the abbreviated hash points at the later commit, so only a ref lookup reaches it.
        _abbreviated = _commit[..12];
        Git(_repository, "branch", _abbreviated, "HEAD");
    }

    void Because() => _checkout = AiPluginSource.Fetch(_root, new("spec", new Uri(_repository).AbsoluteUri, _abbreviated));

    void Destroy() => _checkout.Dispose();

    [Fact] void should_resolve_it_as_a_branch() => File.ReadAllText(Path.Combine(_checkout.Path, "corpus.txt")).ShouldEqual("current");
}
