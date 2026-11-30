// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments.for_VaultDestination.given;

namespace Cratis.Environments.for_VaultDestination;

public class when_a_kv_path_is_invalid : Specification
{
    [Theory]
    [InlineData("secret", "key", "../../sys/x")]
    [InlineData("..", "key", "path")]
    [InlineData("", "key", "path")]
    [InlineData("//secret", "key", "path")]
    [InlineData("secret//", "key", "path")]
    [InlineData("secret/prefix//", "key", "path")]
    [InlineData("secret/prefix//child", "key", "path")]
    [InlineData("secret/prefix/./child", "key", "path")]
    [InlineData("secret?query", "key", "path")]
    [InlineData("secret", "key#fragment", "path")]
    [InlineData("secret", "key", "path/%2e%2e")]
    [InlineData("secret", "key", "path\\child")]
    public async Task should_refuse_before_authentication(string target, string key, string reference)
    {
        using var scenario = new VaultScenario("approle");
        using var vault = new RecordingVault();
        scenario.Variables["VAULT_ADDR"] = "https://vault.example.test";
        var entry = new ConfigEntry(ConfigEntryKind.Reference, reference);
        var cancellation = TestContext.Current.CancellationToken;
        foreach (var operation in new Func<HashiCorpVaultSecretsProvider, Task>[]
        {
            provider => provider.ResolveAsync(key, entry, cancellation),
            provider => provider.RemoveAsync(key, entry, cancellation)
        })
        {
            var error = await Catch.Exception(async () =>
            {
                using var subject = scenario.Open($"hashivault://vault.example.test/{target}", vault);
                await operation(subject);
            });
            error.ShouldBeOfExactType<EnvironmentException>();
        }

        vault.Requests.Count.ShouldEqual(0);
        scenario.CredentialReads.Count.ShouldEqual(0);
    }
}
