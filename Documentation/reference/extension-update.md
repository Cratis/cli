---
title: "cratis extension update: move extension references to newer releases"
description: Update one system's extension or every referenced extension to the newest release in range, and see contract changes and broken uses before the lock is written.
---

`cratis extension update` moves a pin forward. It resolves each reference to the newest release in its range (the newest
release when the model line names no version), shows how the contract changes, and checks every use in the model against the
new contract before it writes [`screenplay.lock`](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md#the-lock). See
[Manage extension packages](extension.md) for references, credentials and [trust](extension.md#trust).

```bash
cratis extension update [SYSTEM] [--dry-run] [--allow-incompatible] [--root <PATH>] [--source <FOLDER|oci://HOST/PREFIX>]
```

## What it does

| Argument or option | Meaning |
| --- | --- |
| `SYSTEM` | The system whose extension to update. Every referenced extension when omitted. All uses of a shared pin are checked, even when a system is selected. A system that names no extension fails `Unresolvable`. |
| `--dry-run` | Report what would change; write nothing. |
| `--allow-incompatible` | Write the lock even when a new contract no longer offers something the model uses. Missing or invalid contract evidence still blocks that reference. |
| `--source <FOLDER\|oci://HOST/PREFIX>` | Resolve only from a vendored folder or private OCI mirror. |

With `--source`, update selects the candidate only from that source and requires the publisher to be on the
[allow-list](extension.md#trust) already. The cached contract can still be used to compare the old pin. If the old
package must be fetched for that comparison, update follows the [locked fetch order](extension.md#explicit-sources)
and does not fall back to the origin or cached package evidence. npm packages cannot be updated from an explicit source.

For each reference the newest release that satisfies its range is resolved and checked for a valid signature, an allowed
publisher, and the publisher the lock already records. Then:

- **Same pin and range.** The reference is `unchanged`. A range change can update the lock even if it selects the same release.
- **Outcomes.** A reference ends as `updated`, `would-update` (with `--dry-run`), `unchanged` or `failed`.
- **A proposed change.** The report compares against the contract the lock pins now. If it is not cached, the pinned release is fetched and authenticated. The report lists:
  - what the new contract adds (`+`): abilities, triggers and components that are new;
  - what it no longer offers or offers differently (`-`): an ability, trigger or component that is gone, or whose typed inputs, returns, payload, properties, raised signals or platform support changed;
  - every use in the model the new contract does not offer (`!`), with the compiler's diagnostic, for example a reaction that waits for a trigger the new contract no longer raises.
- **No incompatible use.** The lock entry is moved: version, digest, contract hash and publisher.
- **An incompatible use.** The lock is **not** changed for that reference unless you pass `--allow-incompatible`. The command
  exits with `5`. Eligible changes for other references can still be written.

How a member compares is decided by what it offers, the same rule the compiler uses when one extension replaces another
([provider compatibility](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md#provider-compatibility)): names and typed shapes, not where a member sits in the
contract file, so reordering alone does not appear in the compatibility diff. A reference that is not locked yet has nothing
to compare; model uses are still checked before it can be pinned.

## Example

```text
$ cratis extension update --dry-run
would-update cratis/stripe 2.4.0 sha256:5b0c…e1
cratis/stripe: 2.3.1 -> 2.4.0
  + ability 'RefundPayment' is new
```

The command flushes its preview before replacing the lock. Plain output then confirms a successful write. In JSON modes the
preview goes to stderr and stdout contains one final JSON report. If the lock changed during review, retry against the current
lock; the command will not overwrite it with the stale proposal.

With `--dry-run` the lock, publisher allow-list and extension cache are untouched; the report still says what would happen.

## Exit codes

The [shared codes](extension.md#exit-codes) apply. `5` also covers an incompatible update that was not written.

## Related

- [`cratis extension restore`](extension-restore.md) fills the cache from the lock.
- [`cratis extension vendor`](extension-vendor.md) copies what the lock now pins.
- [Extension contracts](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md) lists what a contract offers.
- [Stage extension packages](https://github.com/Cratis/Stage/blob/main/Documentation/extensions/packages.md) explains deployment package formats.
- [Building an extension](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/building-an-extension.md) shows how to author one.
