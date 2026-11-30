// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments.for_VaultDestination.given;

namespace Cratis.Environments.for_VaultDestination;

public class when_destination_is_not_trusted : Specification
{
    public static IEnumerable<TheoryDataRow<string, string, string?, bool, string?, string>> RejectedDestinations =>
        from mode in new[] { "token", "approle", "kubernetes" }
        from rejection in new (string Provider, string? Address, bool AllowHttp, string? Mount, string Trust)[]
        {
            ("hashivault://other.example.test/secret", "https://vault.example.test", false, null, "[]"),
            ("hashivault://trusted@evil/secret", "https://evil", false, null, "[]"),
            ("hashivault://vault.example.test\\other/secret", "https://vault.example.test", false, null, "[]"),
            ("hashivault://vault.example.test:8201/secret", "https://vault.example.test:8200", false, null, "[]"),
            ("hashivault://vault.example.test/secret", null, false, null, "[]"),
            ("hashivault+http://127.0.0.1:8200/secret", "https://127.0.0.1:8200", true, null, "[]"),
            ("hashivault+http://127.0.0.1:8200/secret", "http://127.0.0.1:8200", false, null, "[]"),
            ("hashivault+http://vault.example.test:8200/secret", "http://vault.example.test:8200", true, null, "[]"),
            ("hashivault+http://localhost:8200/secret", "http://localhost:8200", true, null, "[]"),
            ("hashivault://vault.example.test/secret", "https://vault.example.test", false, "../other", "[]"),
            ("hashivault://vault.example.test/secret", null, false, null, """[{"origin":"https://vault.example.test","authMount":"%2e%2e"}]""")
        }
        select new TheoryDataRow<string, string, string?, bool, string?, string>(mode, rejection.Provider, rejection.Address, rejection.AllowHttp, rejection.Mount, rejection.Trust);

    [Fact]
    public void should_not_use_a_project_file_named_by_a_process_variable()
    {
        using var scenario = new VaultScenario("token");
        using var vault = new RecordingVault();
        var host = $"{Guid.NewGuid():N}.example.test";
        scenario.Trust($$"""[{"origin":"https://{{host}}","authMount":"approle"}]""");
        scenario.Variables["CRATIS_VAULT_TRUST_FILE"] = scenario.TrustFile;

        var error = Catch.Exception(() => scenario.Open($"hashivault://{host}/secret", vault, useFixtureTrust: false));

        error.ShouldBeOfExactType<EnvironmentException>();
        vault.Requests.Count.ShouldEqual(0);
        scenario.CredentialReads.Count.ShouldEqual(0);
    }

    [Theory]
    [MemberData(nameof(RejectedDestinations))]
    public async Task should_refuse_without_reading_credentials_or_sending_requests(string mode, string provider, string? address, bool allowHttp, string? mount, string trust)
    {
        using var scenario = new VaultScenario(mode);
        using var vault = new RecordingVault();
        scenario.Trust(trust);
        if (address is not null)
        {
            scenario.Variables["VAULT_ADDR"] = address;
        }

        if (allowHttp)
        {
            scenario.Variables["CRATIS_VAULT_ALLOW_HTTP"] = "1";
        }

        if (mount is not null)
        {
            scenario.Variables["VAULT_AUTH_MOUNT"] = mount;
        }

        var error = await Catch.Exception(async () =>
        {
            using var subject = scenario.Open(provider, vault);
            await subject.ResolveAsync("key", new ConfigEntry(ConfigEntryKind.Reference, "fixture"), TestContext.Current.CancellationToken);
        });

        error.ShouldBeOfExactType<EnvironmentException>();
        vault.Requests.Count.ShouldEqual(0);
        scenario.CredentialReads.Count.ShouldEqual(0);
    }
}
