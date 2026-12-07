// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_resuming_a_cleanup_whose_entry_is_live_again : given.a_key_vault_move
{
    async Task Establish()
    {
        await Create("azurekeyvault://old-vault");
        new SecretCleanupJournal(_environments).Schedule("production", SecretStore.From(_environment.Provider), [(Key, _environment.GetEntry(Key)!)]);
    }

    Task Because() => _environment.SetAsync("plain", "x", secret: false);

    [Fact] void should_keep_the_live_secret() => _source.Values[_reference].ShouldEqual(Value);
    [Fact] void should_clear_the_journal() => File.Exists(JournalPath).ShouldBeFalse();
}
