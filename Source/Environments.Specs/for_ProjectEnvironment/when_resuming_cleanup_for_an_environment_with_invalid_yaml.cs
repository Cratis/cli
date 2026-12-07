// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_resuming_cleanup_for_an_environment_with_invalid_yaml : given.a_key_vault_move
{
    ProjectEnvironment _otherEnvironment;

    async Task Establish()
    {
        await Create("azurekeyvault://old-vault");
        _otherEnvironment = ProjectEnvironment.Create(_environments, "other", "azurekeyvault://new-vault", PassphraseSources.Fixed("p"), keyVault: _access);
        new SecretCleanupJournal(_environments).Schedule("production", SecretStore.From(_environment.Provider), [(Key, _environment.GetEntry(Key)!)]);
        await File.WriteAllTextAsync(_environments.PathFor("production"), $"config: [{Value}");
    }

    Task Because() => _otherEnvironment.SetAsync("plain", "x", secret: false);

    [Fact]
    void should_save_the_other_environment_and_warn_without_discarding_the_pending_cleanup()
    {
        _environments.Load("other").Config["plain"].Value.ShouldEqual("x");
        _source.Values.ContainsKey(_reference).ShouldBeTrue();
        File.ReadAllText(JournalPath).ShouldContain(_reference);
        var warning = _otherEnvironment.SecretRemovalWarnings.Single();
        warning.ShouldContain("production");
        warning.ShouldNotContain(Value);
    }
}
