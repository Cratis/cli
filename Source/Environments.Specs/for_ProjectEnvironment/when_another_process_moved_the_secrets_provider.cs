// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_another_process_moved_the_secrets_provider : given.a_key_vault_move
{
    const string NewProvider = "azurekeyvault://new-vault";
    ProjectEnvironment _stale;
    Exception _error;

    async Task Establish()
    {
        await Create("azurekeyvault://old-vault");
        _stale = ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("p"), _access);
        _destination = new InMemoryKeyVault();
        await Move(NewProvider);
    }

    async Task Because() => _error = await Catch.Exception(() => _stale.SetAsync("plain", "x", secret: false));

    [Fact]
    void should_fail_with_the_changed_message()
    {
        _error.ShouldBeOfExactType<EnvironmentException>();
        _error.Message.ShouldContain("Run the command again");
    }

    [Fact] void should_keep_the_new_provider_in_the_file() => _environments.Load("production").SecretsProvider.ShouldEqual(NewProvider);
    [Fact] void should_keep_the_new_reference() => _environments.Load("production").Config[Key].ShouldEqual(new ConfigEntry(ConfigEntryKind.Reference, _reference));
}
