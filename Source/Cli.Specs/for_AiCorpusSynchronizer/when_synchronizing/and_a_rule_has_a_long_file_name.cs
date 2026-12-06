// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_rule_has_a_long_file_name : given.a_pi_corpus
{
    const string Rule = "# Rule with a long file name";
    readonly string _fileName = new string('a', 217) + ".md";

    void Establish() => File.WriteAllText(Path.Combine(_corpus, AiCorpusSynchronizer.ManagedRoot, "rules", _fileName), Rule);

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);

    [Fact] void should_install_the_rule() => File.ReadAllText(Installed(_fileName)).ShouldContain(Rule);
    [Fact] void should_install_without_conflicts() => _result.Conflicts.ShouldBeEmpty();
}
