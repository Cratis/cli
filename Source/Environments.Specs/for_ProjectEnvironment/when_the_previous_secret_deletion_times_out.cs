// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_the_previous_secret_deletion_times_out : given.a_key_vault_move
{
    const string NewProvider = "azurekeyvault://new-vault";

    async Task Establish()
    {
        await Create("azurekeyvault://old-vault");
        _destination = new InMemoryKeyVault();
        _access.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(new TaskCanceledException(Value)));
    }

    Task Because() => Move(NewProvider);

    [Fact]
    void should_finish_the_move_with_cleanup_pending_and_a_redacted_warning()
    {
        _environments.Load("production").SecretsProvider.ShouldEqual(NewProvider);
        _environment.SecretsRemoved.ShouldEqual(0);
        _environment.SecretRemovalWarnings.Single().ShouldNotContain(Value);
        var journal = File.ReadAllText(JournalPath);
        journal.ShouldContain(_reference);
        journal.ShouldNotContain(Value);
    }
}
