---
title: Inspect Cratis Chronicle failed partitions
description: List and inspect the failed partitions where a Chronicle observer hit an unhandled exception, with cratis chronicle failed-partitions.
---

<a id="failed-partitions"></a>

A failed partition is an event source ID where an observer encountered an unhandled exception while processing an event. When a partition fails, Chronicle pauses that partition's processing and records the failure details — the failing sequence number, the exception message, and the number of attempts. All other partitions continue processing normally.

Fixing a failed partition typically involves correcting the application bug that caused the exception and then using `observers retry-partition` to resume processing. A partition that exhausted its retries is quarantined and needs `observers clear-partition-quarantine` first.

## list

Lists all failed partitions across all observers, or for a specific observer.

```bash
cratis chronicle failed-partitions list
```

### Options

| Flag | Description |
|---|---|
| `-e, --event-store <NAME>` | Event store to inspect. Defaults to the active context's event store, then `default`. |
| `-n, --namespace <NAME>` | Namespace to inspect. Defaults to the active context's namespace, then `Default`. |
| `--observer <OBSERVER_ID>` | Filter to a specific observer. |

### Examples

List all failed partitions:

```bash
cratis chronicle failed-partitions list
```

List failed partitions for a specific observer:

```bash
cratis chronicle failed-partitions list --observer my-observer-id
```

Plain output for scripting:

```bash
cratis chronicle failed-partitions list --output plain
```

## show

Shows details about a specific failed partition, including the error message, the failing sequence number, and the attempt history.

```bash
cratis chronicle failed-partitions show <OBSERVER_ID> <PARTITION>
```

### Arguments

| Argument | Description |
|---|---|
| `OBSERVER_ID` | The observer that owns the failed partition. |
| `PARTITION` | The event source ID of the failed partition. |

### Options

| Flag | Description |
|---|---|
| `-e, --event-store <NAME>` | Event store to inspect. Defaults to the active context's event store, then `default`. |
| `-n, --namespace <NAME>` | Namespace to inspect. Defaults to the active context's namespace, then `Default`. |
| `--detailed` | Show full stack traces and all recorded attempts. Defaults to `false`. |

By default, the command shows a truncated error message. Use `--detailed` to see the full stack trace and the history of all previous attempts. Use `--output json` to get the complete error information in a machine-readable form.

### Examples

Show the failed partition summary:

```bash
cratis chronicle failed-partitions show my-observer-id user-42
```

Show full stack traces and all attempt history:

```bash
cratis chronicle failed-partitions show my-observer-id user-42 --detailed
```

Get the full error as JSON:

```bash
cratis chronicle failed-partitions show my-observer-id user-42 -o json
```

### Next Steps

After reviewing a failed partition:

- Fix the application bug that caused the failure.
- Use `observers retry-partition` to resume the partition without replaying from scratch:

  ```bash
  cratis chronicle observers retry-partition my-observer-id user-42
  ```

- If the partition is quarantined (it exhausted its retry attempts), `retry-partition` refuses it and `observers clear-quarantine` only clears the observer. Release it with `observers clear-partition-quarantine`, which resets the retry budget and starts the retry (with `--no-retry` it does not retry immediately, and the partition is retried on its normal retry schedule). Requires Chronicle 19.29.0 or later. The retry re-runs the handler, so side effects that already happened will happen again:

  ```bash
  cratis chronicle failed-partitions list --observer my-observer-id
  cratis chronicle observers clear-partition-quarantine my-observer-id user-42
  ```

- If a projection's or reducer's read model is wrong and must be rebuilt, replay the whole observer with `observers replay`, even when only one partition is wrong:

  ```bash
  cratis chronicle observers replay my-observer-id
  ```

- If a reactor must handle all of one partition's events again, use [`observers replay-partition`](observers.md#replay-partition). Its side effects can repeat, and it does not reset a read model:

  ```bash
  cratis chronicle observers replay-partition my-observer-id user-42
  ```
