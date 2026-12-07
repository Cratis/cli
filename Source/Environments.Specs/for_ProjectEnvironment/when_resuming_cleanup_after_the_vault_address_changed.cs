// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

[Collection(EnvironmentSpecsCollection.Name)]
public class when_resuming_cleanup_after_the_vault_address_changed : given.a_vault_move
{
    async Task Establish()
    {
        await Create("hashivault://new.example.com/secret/cratis");
        var oldStore = SecretStore.From(SecretsProviderSpec.Parse("hashivault://old.example.com/secret/cratis"));
        new SecretCleanupJournal(_environments).Schedule("production", oldStore, [(Key, _environment.GetEntry(Key)!)]);
    }

    Task Because() => _environment.SetAsync("plain", "x", secret: false);

    [Fact]
    void should_warn_about_the_old_entry_without_requesting_deletion()
    {
        _vault.Deletes.ShouldBeEmpty();
        _environment.SecretRemovalWarnings.Single().ShouldContain("old.example.com");
        File.Exists(JournalPath).ShouldBeFalse();
    }
}
