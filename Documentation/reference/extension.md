---
title: Manage Screenplay extension packages with Cratis CLI
description: Restore, update and vendor the extension packages a Screenplay model references, with the lock, allow-list, registry sign-in and exit codes they share.
---

A [Screenplay](screenplay.md) model references an extension package with `extension "<reference>" [version <range>]`
on a system. The compiler never fetches a package or resolves a version range: `screenplay.lock` pins the release and
its digests, and the compiler reads the matching contract from disk. Use `cratis extension` to create and verify packages,
resolve references, move pins and copy artifacts for offline use.

| Command | What it does |
| --- | --- |
| [`cratis extension new`](extension-new.md) | Creates a full extension or a frontend-only component package that already builds and verifies. |
| [`cratis extension verify`](extension-verify.md) | Checks a package folder or a published package: contract, manifest, contents, placeholders, digests and compatibility. |
| [`cratis extension restore`](extension-restore.md) | Fills the cache from the lock. Pins a reference the lock does not have yet. |
| [`cratis extension update`](extension-update.md) | Moves references to the newest release in their range and shows how each contract changes. |
| [`cratis extension vendor`](extension-vendor.md) | Copies locked packages to a folder, or locked OCI packages to a private registry. |

Read [Extension contracts](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md) first for what a package contains, the
[lock format](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md#the-lock) and the diagnostics the compiler reports
([`PLAY1107`–`PLAY1111`](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/diagnostics.md#extension-contracts-and-the-lock)). The
[Screenplay tool](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/tool.md#restore-extensions) restores from a directory without any network; the CLI adds the registries.

## Options the package commands share

`verify`, `restore`, `update` and `vendor` share these options. `cratis extension new` does not take them: it has its own
options (see [Create an extension package](extension-new.md)), and its `-o`/`--output <PATH>` is the folder to create the
package in, not an output format.

| Option | Meaning |
| --- | --- |
| `--root <PATH>` | The model root holding the `.play` files and `screenplay.lock`. Defaults to the current directory, honoring `mcpServers.screenplay.root` in `.cratis/ai.json`. |
| `--source <FOLDER\|oci://HOST/PREFIX>` | Fetch from a vendored folder or from a private registry that mirrors the packages, instead of from the registries the references name. |
| `-e <NAME>`, `--environment <NAME>` | The [environment](../environments/index.md) whose `cratis config` holds registry credentials. |
| `-o <FORMAT>` | The [output format](output-formats.md): readable lines in a terminal, JSON when output is piped. The JSON lists one outcome per reference and, for `update`, the contract changes. |

## Where packages come from

A reference is one of three things. The catalog is a naming convention, not a service.

| Reference | Resolves to |
| --- | --- |
| `"cratis/stripe"` | `ghcr.io/cratis/extension-stripe`, an OCI artifact. |
| `"ghcr.io/acme/extension-ledger"` | That OCI artifact. |
| `"npm:@acme/charts"` | An npm package, for frontend-only packages. |

An OCI package is the artifact at `host/repository:<version>`. Its contract is the layer titled `contract.play`, or the file
`extension/contract.play` inside a tar layer. An npm package keeps `contract.play` at its root. The package **digest** is the OCI
manifest digest, or the SHA-256 of the npm tarball; the lock pins it together with the hash of the contract.

## Compiler cache and vendored artifacts

The compiler looks for `<digest>/contract.extension` first in `extensions` beside the lock, then in the user cache.
Both locations use the locked digest with `:` replaced by `-`. Restore writes the contract to the user cache and
keeps package evidence separately for CLI verification.
A cached contract alone can satisfy the compiler, but it is not enough for the CLI to verify or copy the package.

A vendored artifact is a copy of the package and its signature, not just the contract. A folder copy includes the contract,
package metadata and artifact bytes; an OCI mirror holds the OCI artifact and its signature. The compiler cannot read a
mirror or an arbitrary vendor folder directly. Restore from that source to fill the cache, or vendor into the model's
`extensions` folder so the compiler can read the contracts there.

## Explicit sources

For a locked fetch, the CLI checks `extensions` beside the lock first. If you pass `--source`, the selected folder or
mirror is the only other place it looks: cached package evidence and the origin registry are not fallbacks. When the
CLI resolves a version range, it lists and fetches releases from the selected source only. The source does not grant
trust: provision the publisher allow-list before using copies.

Signed OCI packages can be restored without reaching the origin. npm packages cannot be restored with `--source`, even
from a folder containing the signed tarball: the CLI does not provision trusted npm registry signing keys offline.
Without `--source`, npm signature verification still needs the configured npm registry. There is no shared editor
integration that runs `cratis extension restore` automatically; run restore yourself or include it in CI.

## Registry credentials

Public packages do not need registry credentials. For a private registry, store the credential in the selected environment
with [`cratis config`](../environments/index.md#commands); it is never read from the model or the lock, and no command prints it:

```bash
echo -n "$REGISTRY_TOKEN" | cratis config set extensions.registry.registry.internal.token --secret
cratis config set extensions.registry.registry.internal.username ci
cratis config set extensions.registry.registry.internal.password --secret   # prompts, hidden
```

The key is `extensions.registry.<host>.<field>`, where `<host>` is the registry host with its port when it is not the
default, and the field is `token`, or `username` with `password`. A registry is asked anonymously first; the credential is
read, and a passphrase asked for, only when the registry challenges. An npm registry other than `registry.npmjs.org` is set
with `extensions.npm.registry`.

Registry credentials stay on the registry's HTTPS authority (scheme, host and port) by default. When an OCI registry
names a different HTTPS Bearer token service, the CLI requests a token anonymously and uses it only at the registry.
If the service requires credentials and you trust it, approve its exact HTTPS origin (no path or query) for that registry:

```bash
cratis config set extensions.registry.registry.internal.bearer-realm-authority https://auth.registry.internal
```

This lets the token service receive the registry's credential. For a local HTTP registry, token requests are allowed
only on that same local authority and without Basic credentials. Uploads stay on the registry authority. OCI blob and
npm tarball HTTPS redirects are followed without credentials, and a different HTTPS npm tarball host is fetched anonymously.
Use registry references and source URLs without embedded credentials or URL options; configure credentials separately.

See [Secrets](../environments/secrets.md) for secrets providers and how CI supplies the passphrase.

## Trust

Naming a package in a model is not trusting it. Before a package is pinned, restored or vendored, the CLI checks that it
is signed, that the signature is valid for exactly that package digest, and that the current project allows its publisher.
The CLI checks cached and vendored artifacts again on use; neither a lock entry nor a copy grants trust.

**Signatures.** An OCI package carries a cosign-layout signature artifact tagged `sha256-<manifest digest>.sig`. Its payload
names the manifest digest, the `publisher` identity and the public key; the signature is ECDSA P-256 over SHA-256. An npm
package is signed by its registry over `name@version:integrity` with a key the registry publishes at `/-/npm/v1/keys`, and its
publisher is its scope (`npm:@acme`) or its name. The publisher the lock records is the one the signature names.

**The allow-list.** `.cratis/extensions.json`, committed with the project, lists the publishers it trusts:

```json
{
  "publishers": [
    {
      "publisher": "https://github.com/cratis",
      "key": "sha256:<fingerprint of the publisher's key>",
      "references": ["ghcr.io/cratis/*"]
    },
    { "publisher": "npm:@acme" }
  ]
}
```

`key` is required for OCI packages, which carry their own key, and is ignored for npm packages, whose key the registry
vouches for. `references` limits which resolved references the publisher may supply; `*` matches any run of characters.
An omitted or empty `references` list allows every reference.

For CI or offline restore, provision the allow-list before fetching. Get the OCI publisher identity and key fingerprint
from a trusted channel; a signature proves that a key signed the package, not that you should trust that key. When a
package from the origin first passes signature verification, an interactive run can ask you to accept its publisher.
Review the publisher and, for OCI, the fingerprint before accepting. Acceptance records the publisher without a reference
restriction; add `references` to narrow the entry. An update with `--dry-run` does not save any publisher acceptance.

| Situation | Result |
| --- | --- |
| The package is not signed | Fails `NotSigned`. Nothing to trust. |
| The signature is invalid, signs another package, or the key is not the one the allow-list records | Fails `SignatureInvalid`. A changed key is never offered for trust; review it and edit the allow-list. |
| A validly signed package from the origin has an unlisted publisher and the terminal is interactive | Asks whether to trust the publisher and shows the key fingerprint for OCI. Declining fails `Unallowed`. |
| An unlisted publisher signs a stored or mirrored package, or the run cannot ask (for example, in CI) | Fails `Unallowed`. |
| The publisher is allowed but not for this reference | Fails `Unallowed`. |
| The lock records another publisher than the one that signed | Fails `Mismatched`. |

## Exit codes

| Code | Meaning |
| --- | --- |
| `0` | Every reference succeeded. |
| `1` | A reference or a pinned release could not be found. |
| `2` | A registry could not be reached. |
| `4` | A registry refused the credentials, or asks for one that is not configured. |
| `5` | A reference is not locked (`--locked`), or a package is unallowed, unsigned, mismatched, or incompatible with the model. |

With several failures the most serious code wins: `4`, then `2`, then `5`; `1` only when every failure is a missing package.
The JSON output carries the kind of each failure (`Unresolvable`, `NotSigned`, `SignatureInvalid`, `Unallowed`,
`Mismatched`, `NotLocked`, `Incompatible`, `Unreachable`, `Unauthorized`).

## Related

- [`cratis run`: Extensions](run.md#extensions) explains how the Stage loads the locked packages at runtime.
- [`cratis config`: Extension settings and secrets](../environments/index.md#extension-settings-and-secrets) covers environment values and registry credentials.
- [Stage extension packages](https://github.com/Cratis/Stage/blob/main/Documentation/extensions/packages.md) explains deployment package formats.
- [Building an extension](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/building-an-extension.md) shows how to author and publish a package.
