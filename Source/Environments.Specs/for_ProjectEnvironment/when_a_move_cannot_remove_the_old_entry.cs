// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_a_move_cannot_remove_the_old_entry : given.a_key_vault_move
{
    const string NewProvider = "azurekeyvault://new-vault";

    async Task Establish()
    {
        await Create("azurekeyvault://old-vault");
        _destination = new InMemoryKeyVault();
        _access.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(new InvalidOperationException(Value)));
    }

    Task Because() => Move(NewProvider);

    [Fact] void should_save_the_new_provider() => _environments.Load("production").SecretsProvider.ShouldEqual(NewProvider);
    [Fact] void should_still_hold_the_old_entry() => _source.Values[_reference].ShouldEqual(Value);
    [Fact] void should_report_no_removal() => _environment.SecretsRemoved.ShouldEqual(0);
    [Fact] void should_warn_that_it_will_retry() => _environment.SecretRemovalWarnings.Single().ShouldContain("retried");
    [Fact] void should_redact_the_failure_message() => _environment.SecretRemovalWarnings.Single().ShouldNotContain(Value);
    [Fact] void should_journal_the_reference() => File.ReadAllText(JournalPath).ShouldContain(_reference);
    [Fact] void should_not_journal_the_value() => File.ReadAllText(JournalPath).ShouldNotContain(Value);
}
