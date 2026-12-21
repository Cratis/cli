// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

[Collection(CliSpecsCollection.Name)]
public class and_the_caller_points_git_at_another_repository : given.a_repository_with_pinnable_commits
{
    AiPluginReference _plugin;
    string _caller;
    string _callerHead;
    AiCorpus _checkout;
    string _revision;
    HashSet<string> _links;

    void Establish()
    {
        _plugin = new("spec", new Uri(_repository).AbsoluteUri, _commit);
        _caller = Directory.CreateDirectory(Path.Combine(_root, "caller")).FullName;
        Git(_caller, "init", "--quiet");
        File.WriteAllText(Path.Combine(_caller, "caller.txt"), "caller");
        Git(_caller, "add", ".");
        Git(_caller, "commit", "--quiet", "-m", "caller");
        _callerHead = Git(_caller, "rev-parse", "HEAD");
    }

    void Because()
    {
        var previous = Environment.GetEnvironmentVariable("GIT_DIR");
        Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(_caller, ".git"));
        try
        {
            _checkout = AiPluginSource.Fetch(_root, _plugin);
            _revision = AiCorpusSynchronizer.Revision(_checkout.Path);
            _links = AiPluginSource.CheckoutLinks(_checkout.Path, _plugin);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", previous);
        }
    }

    void Destroy() => _checkout?.Dispose();

    [Fact] void should_check_out_the_commit() => File.ReadAllText(Path.Combine(_checkout.Path, "corpus.txt")).ShouldEqual("pinned");
    [Fact] void should_report_the_revision_of_the_download() => _revision.ShouldEqual(_commit);
    [Fact] void should_inspect_the_links_of_the_download() => _links.ShouldContain(Path.Combine(_checkout.Path, "skills", "review", "linked.md"));
    [Fact] void should_leave_the_callers_repository_where_it_was() => Git(_caller, "rev-parse", "HEAD").ShouldEqual(_callerHead);
}
