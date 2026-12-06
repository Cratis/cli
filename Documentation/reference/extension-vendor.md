---
title: "cratis extension vendor: copy locked extension packages for air-gapped use"
description: Copy locked extension packages with their signatures to a local folder or private OCI registry for verified OCI restores without the origin.
---

`cratis extension vendor` copies the packages [`screenplay.lock`](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md#the-lock) pins to a place you control,
so signed OCI packages can be restored without reaching their original registries. See
[Manage extension packages](extension.md) for references, credentials and [trust](extension.md#trust).

```bash
cratis extension vendor <DESTINATION> [--root <PATH>] [--source <FOLDER|oci://HOST/PREFIX>]
```

## What it does

Every entry of the lock is fetched, then verified against what the lock pins: the digest, the contract hash, a valid signature,
an allowed publisher. Only then is it copied. A package that is unsigned or has changed is not copied, and the command fails.
A reference the lock does not pin for the model's current range fails with `NotLocked`; other valid pins can still be copied. Run
[`cratis extension restore`](extension-restore.md) first.

`<DESTINATION>` is one of:

| Destination | Result |
| --- | --- |
| A folder | One folder per package, named by its digest with `:` as `-`: `contract.extension` (the file the compiler reads), `package.json` (the reference, version, digest and signature) and `parts/` (the artifact: manifest, config and layers, or the npm tarball). |
| `oci://HOST/PREFIX` | The artifact and its signature pushed to your registry at `PREFIX/<repository path>`, so `ghcr.io/cratis/extension-stripe` becomes `HOST/PREFIX/cratis/extension-stripe:<version>`. The manifest is copied byte for byte, so the digest is unchanged. npm packages vendor to folders only. |

A folder copy is staged and checked before it becomes visible to restore. An identical copy is kept as-is; a conflicting
copy is refused without replacing it. For OCI destinations, both the release and signature tags are checked before upload.
The mapping does not include the origin host, so use different mirror prefixes if origins publish different artifacts at
the same repository path and version. For concurrent publishing, use a registry that enforces immutable tags or conditional writes.

Registry credentials for the destination come from `cratis config` under the destination's host, like any other
[registry](extension.md#registry-credentials).

## Restoring from the copy

```bash
# For a lock with only OCI packages:
cratis extension vendor ./vendor
cratis extension restore --locked --source ./vendor

cratis extension vendor oci://registry.internal/mirror
cratis extension restore --locked --source oci://registry.internal/mirror
```

Restore re-verifies a copied OCI artifact against the lock and the project's allow-list. Provision the publisher and its key
fingerprint before restoring; neither restore nor vendor offers first-time publisher acceptance for copies. With `--source`,
both commands check the model's `extensions` folder first, then the selected source. They do not fall back to the original
registry or cached package evidence.

A folder can retain the original npm tarball and registry signature, but this release does not provision trusted npm
registry keys offline. npm packages cannot be mirrored to OCI or restored from an explicit source. The copy's own key
is not trusted. In a mixed lock, the command still processes the OCI references and reports the unsupported npm references
as failures when using an OCI destination or restoring with `--source`.

To compile without filling the user cache first, vendor into the `extensions` folder beside the lock:

```bash
cratis extension vendor ./Model/extensions --root ./Model
```

The compiler reads only the contracts from that folder, before looking in the user cache. The rest of the artifact is for
package verification and copying. [Commit the folder](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md#the-cache-vendoring-and-restore)
if the deployment builds from the repository. For runtime package loading, see [`cratis run`](run.md#extensions).

## Example

```text
$ cratis extension vendor ./vendor
vendored   cratis/stripe 2.3.1 sha256:5b0c…e1
vendored   npm:@acme/charts 1.2.0 sha256:91af…07
```

## Exit codes

The [shared codes](extension.md#exit-codes) apply.

## Related

- [`cratis extension restore`](extension-restore.md) with `--source` restores from the copy.
- [`cratis extension update`](extension-update.md) moves the pins you then vendor.
- [Extension contracts](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md) describes the lock and the compiler's cache.
- [Stage extension packages](https://github.com/Cratis/Stage/blob/main/Documentation/extensions/packages.md) explains deployment package formats.
- [Building an extension](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/building-an-extension.md) shows how to author one.
