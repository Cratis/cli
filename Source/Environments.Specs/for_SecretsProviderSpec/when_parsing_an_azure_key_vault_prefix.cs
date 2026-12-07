// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_SecretsProviderSpec;

public class when_parsing_an_azure_key_vault_prefix : Specification
{
    [Theory]
    [InlineData("azurekeyvault://my-vault/team-a", "my-vault", "team-a")]
    [InlineData("azure-keyvault://my-vault.vault.azure.net/team-a/", "my-vault.vault.azure.net", "team-a")]
    [InlineData("azurekeyvault://https://my-vault.vault.azure.net/team-a", "https://my-vault.vault.azure.net", "team-a")]
    [InlineData("azurekeyvault://my-vault", "my-vault", null)]
    [InlineData("azurekeyvault://https://MY-VAULT.vault.azure.net:443/", "https://MY-VAULT.vault.azure.net:443", null)]
    public void should_preserve_the_provider_specification_and_separate_the_vault_from_the_prefix(string provider, string vault, string? prefix)
    {
        var spec = SecretsProviderSpec.Parse(provider);
        var target = prefix is null ? vault : $"{vault}/{prefix}";
        spec.Kind.ShouldEqual(SecretsProviderKind.AzureKeyVault);
        spec.Target.ShouldEqual(target);
        spec.Text.ShouldEqual($"azurekeyvault://{target}");
        SecretsProviderSpec.ParseAzureTarget(spec.Target).ShouldEqual((vault, prefix));
    }

    [Theory]
    [InlineData("my-vault/team_a")]
    [InlineData("my-vault/-team")]
    [InlineData("my-vault/team-")]
    [InlineData("my-vault/a/b")]
    [InlineData("my-vault/équipe")]
    [InlineData("my-vault/1234567890123456789012345678901234567890123456789012345678901234")]
    [InlineData("https://my-vault.vault.azure.net/a/../b")]
    [InlineData("https://my-vault.vault.azure.net/%61")]
    public void should_reject_invalid_prefixes(string target) =>
        Catch.Exception(() => SecretsProviderSpec.Parse($"azurekeyvault://{target}")).ShouldBeOfExactType<EnvironmentException>();
}
