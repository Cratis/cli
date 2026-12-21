---
title: Event querying with Cratis CLI
description: Query events from a Chronicle event sequence and read its tail sequence number with cratis chronicle events, to verify appends and inspect content.
---

The `events` commands let you query events from an event sequence and retrieve the highest used sequence number. Use these commands to verify that events were appended, inspect their content, and understand the current state of an event log.

## get

Retrieves events from an event sequence, with optional filtering by range, event source, and event type.

```bash
cratis chronicle events get
```

### Options

| Flag | Description |
|---|---|
| `-e, --event-store <NAME>` | Event store to query. Defaults to the active context's event store, then `default`. |
| `-n, --namespace <NAME>` | Namespace to query. Defaults to the active context's namespace, then `Default`. |
| `--sequence <NAME>` | Event sequence to query. Defaults to the event log. |
| `--from <SEQUENCE_NUMBER>` | Start of the sequence range (inclusive, 0-based). Defaults to `0`. |
| `--to <SEQUENCE_NUMBER>` | Highest sequence number to print (inclusive). Applied by the CLI after retrieval; see [Bound the retrieval](#bound-the-retrieval). Omit to print everything retrieved. |
| `--event-source-id <ID>` | Filter events to a single event source. |
| `--event-type <TYPES>` | Comma-separated event type identifiers. Filtering uses only identifiers; a `+<generation>` suffix is accepted but does not restrict generation. |

### Bound the retrieval

The command has no limit or paging option, and `--to` does not stop the server early. The CLI requests every event from `--from` onward, then drops events above `--to` before printing. Event source and event type filters narrow the result, not the amount of the log the request covers.

A small `--from`/`--to` interval is therefore only a small output. To keep a request cheap:

1. Read the tail with [`events tail`](#tail).
2. Set `--from` close to that tail, or to a sequence number you already know from the action you are checking.
3. Add `--to` if you also want to cap the output.

`--from 0` on a large log can retrieve all of it. Do this only when you intend to read the whole log.

### Output tip

Use `--output plain` when processing events in scripts. It is much smaller than JSON, which includes the context, causation and content of each event.

### Examples

Get events from sequence number 100 to 200. The CLI still retrieves everything from 100 onward:

```bash
cratis chronicle events get --from 100 --to 200
```

Read only recent events by starting near the tail:

```bash
TAIL=$(cratis chronicle events tail -q)
cratis chronicle events get --from $((TAIL - 20)) --output plain
```

Get every event in the log. On a large log this can be slow and large:

```bash
cratis chronicle events get
```

Get the events for a specific event source (from sequence number `0` unless you set `--from`):

```bash
cratis chronicle events get --event-source-id "user-42"
```

Filter to a single event type:

```bash
cratis chronicle events get --event-type UserRegistered
```

Adding `+2` still filters only by the `UserRegistered` identifier, not by generation:

```bash
cratis chronicle events get --event-type UserRegistered+2
```

Filter to multiple event types:

```bash
cratis chronicle events get --event-type UserRegistered,UserEmailChanged
```

Combine filters for targeted inspection:

```bash
cratis chronicle events get --event-source-id "user-42" --event-type UserRegistered --output json
```

## tail

Gets the highest used sequence number in an event sequence. This is the tail of the log — the sequence number of the last appended event. It is not a count of events: gaps may exist in the sequence if events were redacted or sequences were not used contiguously.

```bash
cratis chronicle events tail
```

### Options

| Flag | Description |
|---|---|
| `-e, --event-store <NAME>` | Event store to query. Defaults to the active context's event store, then `default`. |
| `-n, --namespace <NAME>` | Namespace to query. Defaults to the active context's namespace, then `Default`. |
| `--sequence <NAME>` | Event sequence to query. Defaults to the event log. |
| `--event-type <TYPE>` | Return the tail sequence number for a specific event type. |
| `--event-source-id <ID>` | Return the tail sequence number for a specific event source. |

### Output

With `--output plain`, the command prints a `TailSequenceNumber` header line followed by the number. Use `-q` (`--quiet`) to get only the number on one line, making it easy to capture in a script:

```bash
TAIL=$(cratis chronicle events tail -q)
```

### Examples

Get the tail sequence number of the event log:

```bash
cratis chronicle events tail
```

Get the tail for a specific event source:

```bash
cratis chronicle events tail --event-source-id "user-42"
```

Get the tail for a specific event type:

```bash
cratis chronicle events tail --event-type UserRegistered
```

Capture the tail number in a script:

```bash
TAIL=$(cratis chronicle events tail -e myapp -q)
echo "Current tail: $TAIL"
```
