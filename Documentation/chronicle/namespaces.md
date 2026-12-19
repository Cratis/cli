---
title: Namespace inspection with Cratis CLI
description: Use Cratis CLI to list namespaces in a Chronicle event store and inspect the data partitions used to separate tenants or environments.
---

A namespace is an isolated tenant partition within an event store. All event sequences, observers, projections, and read models operate within a specific namespace. Separating tenants by namespace lets a single event store serve multiple customers or environments without sharing state.

The default namespace is `Default`. Most commands target `Default` unless you specify `-n`.

## list

Lists the names of all namespaces in an event store.

```bash
cratis chronicle namespaces list [-e <NAME>] [-o <FORMAT>] [-q]
```

### Options

| Flag | Description |
|---|---|
| `-e, --event-store <NAME>` | Event store to inspect. Defaults to the active context's event store, then `default`. |
| `-o, --output <FORMAT>` | Output format: `table`, `plain`, `json`, `json-compact`. |
| `-q, --quiet` | Print only the namespace names, one per line. |

The command also accepts `-n, --namespace` and `--server`, but the list does not depend on `-n`: it returns every namespace in the event store.

### Output

The output has one column, `Namespace`. In a terminal the default is a table. When standard output is redirected the default is indented JSON, which is an array of strings. This example shows the table for an event store with two customer namespaces (your names will differ):

```text
╭────────────╮
│ Namespace  │
├────────────┤
│ Default    │
│ customer-a │
│ customer-b │
╰────────────╯
```

The same event store with `-o json-compact` and with `-o plain`:

```json
["Default","customer-a","customer-b"]
```

```text
Namespace
Default
customer-a
customer-b
```

Plain output is tab-separated with a header line. With `-q` the header is omitted and each line is one name.

## Workflow: inspect one tenant at a time

When each customer has its own namespace, the same event store holds separate event sequences, observers and read models per customer. The namespace list tells you which tenants exist. The other Chronicle commands that take `-n` then show one tenant's data. This example uses `observers list`, which accepts `-e` and `-n`.

1. Find the tenants:

    ```bash
    cratis chronicle namespaces list -e myapp
    ```

2. Inspect one tenant by passing `-n`:

    ```bash
    cratis chronicle observers list -e myapp -n customer-a
    ```

3. To stay on that tenant for several commands, save it in the active context and drop the flag. An explicit `-n` still overrides the saved value:

    ```bash
    cratis context set-value namespace customer-a
    cratis chronicle observers list -e myapp
    ```

    Namespace resolution order is the `-n` flag, then the active context, then `Default`.

4. To check every tenant, loop over the names:

    ```bash
    for ns in $(cratis chronicle namespaces list -e myapp -q); do
      echo "== $ns"
      cratis chronicle observers list -e myapp -n "$ns" -o plain
    done
    ```

Run `namespaces list` first to confirm the spelling of a tenant name before you pass it to `-n`.

## Examples

List namespaces in the default event store:

```bash
cratis chronicle namespaces list
```

List namespaces in a named event store:

```bash
cratis chronicle namespaces list -e myapp
```

List in plain format for scripting:

```bash
cratis chronicle namespaces list -e myapp --output plain
```

List namespaces across all event stores:

```bash
cratis chronicle event-stores list -q | xargs -I {} cratis chronicle namespaces list -e {}
```

## Errors

If the CLI cannot reach the Chronicle server, it prints a connection error with a hint and exits with code `2`. Use `--server` or the active context to point at the right server; see [Chronicle](index.md).
