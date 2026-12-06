// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Environments.for_VaultDestination.given;

sealed class VaultScenario : IDisposable
{
    readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("cratis-vault-");

    public VaultScenario(string mode)
    {
        Trust("[]");
        switch (mode)
        {
            case "token":
                Variables["VAULT_TOKEN"] = "fixture-token";
                break;
            case "approle":
                Variables["VAULT_ROLE_ID"] = "fixture-role-id";
                Variables["VAULT_SECRET_ID"] = "fixture-secret-id";
                break;
            case "kubernetes":
                var tokenFile = Path.Combine(_directory.FullName, "jwt");
                File.WriteAllText(tokenFile, "fixture-jwt");
                Variables["VAULT_K8S_ROLE"] = "fixture-role";
                Variables["VAULT_K8S_TOKEN_FILE"] = tokenFile;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }
    }

    public Dictionary<string, string> Variables { get; } = [];

    public List<string> CredentialReads { get; } = [];

    public string TrustFile => Path.Combine(_directory.FullName, "vault-trust.json");

    public void Trust(string json) => File.WriteAllText(TrustFile, json);

    public HashiCorpVaultSecretsProvider Open(string projectProvider, HttpMessageHandler? handler = null, bool useFixtureTrust = true)
    {
        var document = EnvironmentYaml.Parse($"secretsProvider: {projectProvider}");
        return new(SecretsProviderSpec.Parse(document.SecretsProvider), "production", handler, Read, useFixtureTrust ? TrustFile : null);
    }

    public void Dispose() => _directory.Delete(recursive: true);

    string? Read(string name)
    {
        if (name is not ("VAULT_ADDR" or "VAULT_AUTH_MOUNT" or "CRATIS_VAULT_ALLOW_HTTP" or "VAULT_NAMESPACE"))
        {
            CredentialReads.Add(name);
        }

        return Variables.GetValueOrDefault(name);
    }
}

sealed class RecordingVault : HttpMessageHandler
{
    public List<(Uri Uri, string? Token, string? Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var token = request.Headers.TryGetValues("X-Vault-Token", out var values) ? values.Single() : null;
        Requests.Add((request.RequestUri!, token, body));
        var json = request.Method == HttpMethod.Post
            ? """{"auth":{"client_token":"fixture-token"}}"""
            : """{"data":{"data":{"value":"fixture-value"}}}""";
        return new(HttpStatusCode.OK) { Content = new StringContent(json) };
    }
}
