// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Environments.for_AzureKeyVaultSecretsProvider;

public class when_naming_with_a_prefix : Specification
{
    [Fact]
    void should_keep_the_default_name_byte_identical() =>
        AzureKeyVaultSecretsProvider.NameFor("production", "a:b")
            .ShouldEqual($"cratis-production-a-b-{Hash("production\na:b")}");

    [Fact]
    void should_use_the_prefix_in_both_the_name_and_the_hash()
    {
        var teamA = AzureKeyVaultSecretsProvider.NameFor("production", "a:b", "team-a");
        teamA.ShouldEqual($"team-a-production-a-b-{Hash("team-a\nproduction\na:b")}");
        teamA.ShouldNotEqual(AzureKeyVaultSecretsProvider.NameFor("production", "a:b", "team-b"));
        teamA.ShouldNotEqual(AzureKeyVaultSecretsProvider.NameFor("production", "a:b"));
    }

    [Fact]
    void should_keep_long_names_within_azure_limits()
    {
        var name = AzureKeyVaultSecretsProvider.NameFor("production", new string('x', 200), new string('p', 63));
        (name.Length <= 127 && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '-')).ShouldBeTrue();
    }

    [Fact]
    void should_reject_an_invalid_prefix_at_construction() =>
        Catch.Exception(() => _ = new AzureKeyVaultSecretsProvider("production", new InMemoryKeyVault(), "team_a"))
            .ShouldBeOfExactType<EnvironmentException>();

    static string Hash(string input) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input)))[..8];
}
