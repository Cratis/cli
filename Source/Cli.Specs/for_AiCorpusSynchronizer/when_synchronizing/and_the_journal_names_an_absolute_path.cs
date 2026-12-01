// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_journal_names_an_absolute_path : given.a_crafted_journal
{
    void Establish() => Craft($"{{\"Kind\":\"file\",\"Path\":{System.Text.Json.JsonSerializer.Serialize(_victim)},\"Source\":\"rules/general.md\",\"Before\":\"{VictimHash}\"}}");

    void Because() => Synchronize();

    [Fact] void should_refuse_to_synchronize() => _error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
    [Fact] void should_write_and_delete_nothing() => NothingChanged.ShouldBeTrue();
}
