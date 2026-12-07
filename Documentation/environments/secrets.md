---
title: Store, read and rotate secrets with the Cratis CLI
description: Use the Cratis CLI to store and read environment secrets, replace a secret value, change a passphrase or move secrets to a vault.
---

<a id="secrets"></a>

The Cratis CLI stores environment secrets as encrypted values or vault references when you use `--secret`. Use it for passwords and signing keys; values saved without this flag remain plain text.

Each [environment](index.md) has a secrets provider, which determines where its secrets are stored. Choose one when creating the environment: passphrase encryption is the default, or you can use Azure Key Vault or HashiCorp Vault. The following commands are alternatives; run one to create `production`.

```bash
cratis env init production                                                    # passphrase (default)
cratis env init production --secrets-provider azurekeyvault://my-vault
cratis env init production --secrets-provider hashivault://vault.example.com:8200/secret/cratis
```

<a id="setting-and-reading-secrets"></a>

## Store a secret

Before setting a value, [select the environment](index.md#selecting-an-environment) you want to change, or pass `-e production` to each `config` command below. Creating an environment does not select it.

Use `cratis config set` with `--secret`. The command rejects a value passed as an argument with this flag. Instead, pipe the value from an existing environment variable, or type it at the hidden prompt:

```bash
echo -n "$SMTP_PASSWORD" | cratis config set smtp:password --secret
cratis config set smtp:password --secret        # prompts, hidden
```

These are two ways to set the same key. Avoid typing a literal secret into the shell command: that text can be recorded in shell history even if the CLI reads it through a pipe. The command reports the key and environment after storing the value, without echoing the secret.

## Read a secret

`cratis config get` shows `[secret]` by default. Add `--show-secret` when you need the actual value:

```bash
cratis config get smtp:password                 # [secret]
cratis config get smtp:password --show-secret   # the value
```

Without the flag, `get` does not decrypt or fetch the secret. Listing configuration with `cratis config` also shows `[secret]` without resolving it. With `--show-secret`, the value appears in command output, including JSON output if selected, so keep that output out of shared logs.

## Rotate a secret

To replace one stored password or key, run `cratis config set smtp:password --secret` again and supply the new value. This updates the environment's stored value; it does not change the password on the SMTP server. Coordinate that change with the service that issues or accepts the credential.

If you need to change the passphrase protecting all secrets instead, use [Changing the passphrase](#changing-the-passphrase). To move secrets between storage providers, use [Changing the provider](#changing-the-provider).

## Passphrase provider

The default provider encrypts secrets in the environment file with AES-256-GCM. It derives the encryption key from your passphrase using PBKDF2-SHA256 and a random salt, recorded as `encryptionSalt`. Each environment gets its own salt. The file also records the key derivation algorithm and iteration count, which defaults to 600,000.

Each encrypted value is stored as `secure: <base64>`, containing a nonce, authentication tag and ciphertext. Encryption binds the value to its configuration key, so copying the ciphertext to a different key fails authentication. A separate verification value detects a wrong passphrase and returns exit code `4` before decrypting a secret value.

For an existing environment, the CLI reads the passphrase from `CRATIS_PASSPHRASE`, then the file named by `CRATIS_PASSPHRASE_FILE`, then a hidden prompt, using the first available source. It does not save the passphrase in the environment file. Before committing that file, review any plain-text configuration entries and keep the passphrase out of the repository.

### Changing the passphrase

```bash
cratis env change-passphrase -e production
```

This re-encrypts every secret with a new passphrase and salt, without changing the secret values themselves. The current passphrase is needed to decrypt the existing values. Supply the new one through `CRATIS_NEW_PASSPHRASE`, the file named by `CRATIS_NEW_PASSPHRASE_FILE`, or a hidden prompt, in that order. At the prompt, enter it twice to confirm.

## Azure Key Vault provider

Use `azurekeyvault://<vault>[/<prefix>]` to keep secret values in Azure Key Vault and only their names in the environment file as `ref:` entries. The vault target can be a name (`my-vault` means `https://my-vault.vault.azure.net`), a full vault host or an HTTPS URL. A prefix must be 1–63 ASCII letters, digits or dashes, and cannot start or end with a dash.

Without a prefix, secret names follow `cratis-<environment>-<key>-<hash>`. With a prefix, they follow `<prefix>-<environment>-<key>-<hash>`. The provider replaces characters other than ASCII letters and digits with dashes in the part before the hash.

Authentication uses `DefaultAzureCredential`, which supports Azure CLI login, managed identity and workload identity. Configure credentials with access to the vault before storing or reading a secret.

## HashiCorp Vault provider

Use `hashivault://<address>/<mount>[/<path>]`, for example `hashivault://vault.example.com:8200/secret/cratis`, for HashiCorp Vault. The mount must use KV v2, Vault's versioned key-value secrets engine. The provider stores each secret at `<path>/<environment>/<key>` within that mount; the path defaults to `cratis`. The environment file holds that path as `ref:`.

Before Cratis reads credentials, the Vault origin (scheme, host and port) must match a destination you trust outside the project. For a single Vault server, set `VAULT_ADDR`, for example `https://vault.example.com:8200`. Use an origin, not a URL with a path. The project's secrets provider setting does not grant trust.

For multiple servers, add them to a user-controlled `~/.cratis/vault-trust.json` file:

```json
[
  { "origin": "https://vault.example.com:8200", "authMount": "approle" },
  { "origin": "https://another-vault.example.com:8200", "authMount": "team/approle" }
]
```

Keep this file under your user profile, outside any checkout, and do not link it to a project file. Use one entry per origin. A file entry takes precedence over `VAULT_ADDR` for the same origin and supplies its auth mount; this is separate from the KV mount in the provider URL. Every trusted origin may receive the Vault credentials available to the CLI. Only add an origin if you trust it with every credential you make available. Cratis does not follow Vault redirects: configure the origin that serves the requests directly.

Connections use HTTPS by default. For local development only, `hashivault+http://` also requires `CRATIS_VAULT_ALLOW_HTTP=1` and an explicitly trusted HTTP origin using a loopback IP address such as `127.0.0.1` or `[::1]`. Do not enable this for production credentials.

Configure authentication through environment variables. The provider checks token, AppRole and Kubernetes authentication in that order:

| Method | Variables |
|---|---|
| Token | `VAULT_TOKEN` |
| AppRole | `VAULT_ROLE_ID`, `VAULT_SECRET_ID` |
| Kubernetes | `VAULT_K8S_ROLE`, and the service account token from `VAULT_K8S_TOKEN_FILE` (use an absolute path; default `/var/run/secrets/kubernetes.io/serviceaccount/token`) |

For a destination trusted via `VAULT_ADDR`, `VAULT_AUTH_MOUNT` overrides the auth method mount (defaults: `approle` and `kubernetes`). `VAULT_NAMESPACE` sets the Vault namespace.

## Sharing a vault between projects

The default names (`cratis-<environment>-<key>-<hash>` in Azure Key Vault and `cratis/<environment>/<key>` in HashiCorp Vault) do not include the project name. Two projects that use the same vault, environment name and key read and overwrite the same secret. Removing or moving the secret in one project can delete it for the other.

Use a separate vault or a unique prefix for each project, such as `azurekeyvault://my-vault/my-project` or `hashivault://vault.example.com:8200/secret/my-project`.

To switch an existing environment, run `cratis env change-secrets-provider <spec-with-prefix>`. It moves the secrets and removes the old names when safe. If projects already share a secret, coordinate the move first: cleanup can remove a name that another project still uses.

## Changing the provider

```bash
cratis env change-secrets-provider azurekeyvault://my-vault -e production
```

Make sure you can read from the current provider and write to the target provider before running this command. When moving between two HashiCorp Vault servers, trust both origins before starting. The CLI reads each secret through the current provider and stores it through the new one. Moving to a vault replaces `secure:` values with `ref:` entries; moving back to `passphrase` requires a new passphrase. Secret values are not written to the environment file in plain text during the move.

After saving the new file, the CLI requests deletion of old vault entries only when it can distinguish them from the new entries:

- **Azure Key Vault:** a different normalized vault host identifies a different vault, even when the secret reference is unchanged. Host names are case-insensitive; a trailing slash or the default HTTPS port does not identify a different vault. Alias forms of the same endpoint keep the entry and produce a warning.
- **HashiCorp Vault:** the store is the server address, mount and namespace captured when the provider is opened. Within the same normalized server address, a different mount or namespace identifies a different store. Different server addresses may be DNS aliases or load balancers for the same server, so the CLI keeps the old entry and warns with its location and key. Before removing the old entry manually, verify that it is separate from the new entry.
- **Within the same store:** a changed prefix changes the reference, so the old entry is deleted. An unchanged provider and reference need no deletion.

Server normalization ignores scheme and host casing, trailing slashes and default ports. Other uncertain endpoint differences retain the old entry with a warning. JSON output counts only successful removal requests in `secretsRemoved` and includes retained-entry warnings in `warnings`; warnings are also printed to standard error.

For Azure Key Vault, the CLI starts deletion; it does not purge the secret. Soft-delete keeps deleted secrets recoverable for the vault's configured retention period.

Once the secrets are in place, [check for missing model keys](index.md#missing-keys) before running the application.

## Concurrent changes and interrupted cleanup

The CLI locks environment changes for the project using `<state>/cratis/<project-path-hash>/environments.lock`. If another command holds the lock, wait for it to finish before trying again. If an edit conflicts with a change already on disk, the CLI leaves the file in place and asks you to “Run the command again.”

If an old vault entry cannot be deleted after an environment change is saved, the command succeeds with a warning. The CLI records the pending cleanup in `<state>/cratis/<project-path-hash>/environments.cleanup.json`, with references only, never secret values. The next configuration or secrets provider change to any environment in the project retries the cleanup. If the reference is in use again, the CLI does not delete it. If a warning identifies a different Vault namespace, set `VAULT_NAMESPACE` to the named namespace before retrying. Delete the journal file to abandon pending cleanup without deleting the referenced vault entries.

Set `XDG_STATE_HOME` to an absolute path outside `.cratis/` to override the user state directory on any OS. Otherwise, `<state>` is:

| OS | User state directory |
|---|---|
| Windows | Local Application Data (`%LOCALAPPDATA%`) |
| macOS | `~/Library/Application Support` |
| Linux and other platforms | `~/.local/state` |
