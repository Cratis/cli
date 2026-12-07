// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

[Collection(EnvironmentSpecsCollection.Name)]
public class when_resuming_a_cleanup_from_another_vault_namespace : given.a_vault_move
{
    async Task Establish()
    {
        await Create("hashivault://vault.example.com/secret/cratis");
        var store = SecretStore.From(_environment.Provider) with { Namespace = "team-a" };
        new SecretCleanupJournal(_environments).Schedule("production", store, [(Key, _environment.GetEntry(Key)!)]);
    }

    Task Because() => _environment.SetAsync("plain", "x", secret: false);

    [Fact] void should_not_request_deletion() => _vault.Deletes.ShouldBeEmpty();
    [Fact] void should_keep_the_journal() => File.Exists(JournalPath).ShouldBeTrue();
    [Fact] void should_report_the_namespace_needed_to_retry() => _environment.SecretRemovalWarnings.Single().ShouldContain("VAULT_NAMESPACE=team-a");
}
