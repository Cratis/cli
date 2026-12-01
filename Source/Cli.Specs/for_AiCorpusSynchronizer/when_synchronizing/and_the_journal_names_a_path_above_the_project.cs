// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_journal_names_a_path_above_the_project : given.a_crafted_journal
{
    void Establish() => Craft(
        "{\"Kind\":\"instructionsSource\",\"Path\":\".cratis/ai/rules/project.md\",\"Before\":\"x\"}," +
        $"{{\"Kind\":\"instructions\",\"Path\":\".cratis/ai/rules/project/../../../../../{Path.GetFileName(_victim)}\",\"After\":\"{VictimHash}\"}}," +
        "{\"Kind\":\"instructions\",\"Path\":\".cratis/ai/rules/project.md\",\"After\":\"y\"}");

    void Because() => Synchronize();

    [Fact] void should_refuse_to_synchronize() => _error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
    [Fact] void should_write_and_delete_nothing() => NothingChanged.ShouldBeTrue();
}
