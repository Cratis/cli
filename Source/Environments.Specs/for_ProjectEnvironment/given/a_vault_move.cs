// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments.Secrets;

namespace Cratis.Environments.for_ProjectEnvironment.given;

public class a_vault_move : a_temp_project
{
    protected const string Key = "smtp:password";
    protected const string Value = "fixture-value";
    protected const string OtherKey = "smtp:user";
    protected const string OtherValue = "other-fixture-value";
    protected string _sharedLocation;
    protected ProjectEnvironment _environment;
    protected VaultStorage _vault;
    protected string _resolved;
    protected string _originalLocation;
    string? _previousToken;
    string? _previousNamespace;
    string _trustFile;

    void Establish()
    {
        _previousToken = Environment.GetEnvironmentVariable("VAULT_TOKEN");
        _previousNamespace = Environment.GetEnvironmentVariable("VAULT_NAMESPACE");
        _trustFile = Path.Combine(_root, "fixture-vault-trust.json");
        File.WriteAllText(_trustFile,
            """[{"origin":"https://vault.example.com","authMount":"approle"},""" +
            """{"origin":"https://old.example.com","authMount":"approle"},""" +
            """{"origin":"https://new.example.com","authMount":"approle"}]""");
        Environment.SetEnvironmentVariable("VAULT_TOKEN", "fixture-token");
        Environment.SetEnvironmentVariable("VAULT_NAMESPACE", null);
        _vault = new VaultStorage();
    }

    protected async Task Create(string provider)
    {
        HashiCorpVaultSecretsProvider CreateProvider(SecretsProviderSpec spec, string name) => new(spec, name, _vault, Environment.GetEnvironmentVariable, _trustFile);
        _environment = ProjectEnvironment.CreateWithVaultProvider(_environments, "production", provider, PassphraseSources.Fixed("p"), CreateProvider, null, null);
        await _environment.SetAsync(Key, Value, secret: true);
        _originalLocation = _vault.Values.Keys.Single();
    }

    protected async Task PointKeyAtAnotherKeysEntry()
    {
        await _environment.SetAsync(OtherKey, OtherValue, secret: true);
        _sharedLocation = _vault.Values.Keys.Single(location => location != _originalLocation);
        _environment.Document.Config[Key] = _environment.Document.Config[OtherKey];
    }

    protected async Task Move(string provider)
    {
        await _environment.ChangeSecretsProviderAsync(provider);
        _resolved = await _environment.GetValueAsync(Key);
    }

    void Destroy()
    {
        _vault.Dispose();
        Environment.SetEnvironmentVariable("VAULT_TOKEN", _previousToken);
        Environment.SetEnvironmentVariable("VAULT_NAMESPACE", _previousNamespace);
    }
}
