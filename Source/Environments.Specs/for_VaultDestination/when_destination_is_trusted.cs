// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Environments.for_VaultDestination.given;

namespace Cratis.Environments.for_VaultDestination;

public class when_destination_is_trusted : Specification
{
    [Theory]
    [InlineData("secret/app")]
    [InlineData("secret/app/")]
    [InlineData("/secret//app/")]
    public async Task should_store_at_the_same_path_with_or_without_edge_slashes(string target)
    {
        using var setup = new VaultScenario("token");
        using var vault = new RecordingVault();
        setup.Variables["VAULT_ADDR"] = "https://vault.example.test";
        using var subject = setup.Open($"hashivault://vault.example.test/{target}", vault);

        var entry = await subject.StoreAsync("key", "fixture-value", TestContext.Current.CancellationToken);

        entry.ShouldEqual(new ConfigEntry(ConfigEntryKind.Reference, "app/production/key"));
        vault.Requests.Single().Uri.ShouldEqual(new Uri("https://vault.example.test/v1/secret/data/app/production/key"));
    }

    public static IEnumerable<TheoryDataRow<string, string?, string?, string>> TrustedDestinations =>
        from mode in new (string Name, string? Property, string? Value)[]
        {
            ("token", null, null), ("approle", "secret_id", "fixture-secret-id"), ("kubernetes", "jwt", "fixture-jwt")
        }
        from configuration in new[] { "ambient", "user file", "loopback" }
        select new TheoryDataRow<string, string?, string?, string>(mode.Name, mode.Property, mode.Value, configuration);

    [Theory]
    [MemberData(nameof(TrustedDestinations))]
    public async Task should_authenticate_and_read_from_the_trusted_origin(string mode, string? property, string? credential, string configuration)
    {
        using var setup = new VaultScenario(mode);
        using var vault = new RecordingVault();
        var origin = "https://vault.example.test:8200";
        var provider = "hashivault://VAULT.EXAMPLE.TEST:8200/secret";
        var mount = mode;
        switch (configuration)
        {
            case "user file":
                setup.Trust("""[{"origin":"https://vault.example.test:8200","authMount":"custom/identity"}]""");
                setup.Variables["VAULT_AUTH_MOUNT"] = "different";
                mount = "custom/identity";
                break;
            case "loopback":
                origin = "http://127.0.0.1:8200";
                provider = "hashivault+http://127.0.0.1:8200/secret";
                setup.Variables["CRATIS_VAULT_ALLOW_HTTP"] = "1";
                setup.Variables["VAULT_AUTH_MOUNT"] = "development";
                mount = "development";
                break;
        }

        setup.Variables["VAULT_ADDR"] = origin;
        using var subject = setup.Open(provider, vault);
        var value = await subject.ResolveAsync("key", new ConfigEntry(ConfigEntryKind.Reference, "fixture"), TestContext.Current.CancellationToken);

        value.ShouldEqual("fixture-value");
        vault.Requests.Count.ShouldEqual(property is null ? 1 : 2);
        if (property is not null)
        {
            var login = vault.Requests[0];
            login.Uri.ShouldEqual(new Uri($"{origin}/v1/auth/{mount}/login"));
            using var body = JsonDocument.Parse(login.Body!);
            body.RootElement.GetProperty(property).GetString().ShouldEqual(credential);
        }

        var read = vault.Requests[^1];
        read.Uri.ShouldEqual(new Uri($"{origin}/v1/secret/data/fixture"));
        read.Token.ShouldEqual("fixture-token");
    }
}
