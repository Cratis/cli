---
title: arc commands list
description: List the command endpoints registered in a running Cratis Arc application with cratis arc commands list, including its options and output columns.
---

Lists the command endpoints registered in a running Arc application. It sends one `GET` request to `/.cratis/commands` and prints what the application reports. It does not execute any command.

## When to use it

- **Discovery.** Find the route for a command without reading the application's source. Each row shows the name, the namespace and the HTTP `POST` route to call.
- **Debugging.** When a generated client gets a `404`, compare the route it calls with the route the running application registered. If the command is missing from the list, the application is not running the build you expect or has not registered the command.
- **Scripting.** Export the catalog as JSON and feed it to other tools.

## Usage

```bash
cratis arc commands list [--url <URL>] [-o <FORMAT>] [-q]
```

## Options

| Option | Description |
|---|---|
| `--url <URL>` | Base URL of the Arc application. Without it the CLI uses the `ARC_URL` environment variable, then the `applicationUrl` in `Properties/launchSettings.json`, then `http://localhost:5000`. |
| `-o, --output <FORMAT>` | Output format: `table`, `plain`, `json`, `json-compact`. |
| `-q, --quiet` | Print only the `Name` of each row, one per line. |

## Output

In a terminal the default is a table. When standard output is redirected the default is indented JSON, and when `NO_COLOR` is set it is tab-separated `plain`. An AI agent environment defaults to `json-compact`. Pass `-o` to choose explicitly.

Table columns:

| Column | Description |
|---|---|
| Name | The simple type name of the command. |
| Namespace | The namespace of the command. |
| Route | The HTTP `POST` route registered for the command. |
| Summary | The XML documentation summary of the command type. |

Example output (your commands, routes and summaries will differ):

```text
╭──────────────────┬──────────────────┬──────────────────────────────────┬─────────────────────────────────╮
│ Name             │ Namespace        │ Route                            │ Summary                         │
├──────────────────┼──────────────────┼──────────────────────────────────┼─────────────────────────────────┤
│ OpenDebitAccount │ Banking.Accounts │ /api/accounts/open-debit-account │ Opens a debit account.          │
│ DepositFunds     │ Banking.Accounts │ /api/accounts/deposit-funds      │ Deposits funds into an account. │
╰──────────────────┴──────────────────┴──────────────────────────────────┴─────────────────────────────────╯
```

## JSON and scripting

The JSON formats print the catalog as an array with camelCase property names. They include the fully qualified `type`, which the table does not show, and omit properties the application did not send.

```bash
cratis arc commands list -o json-compact
```

```json
[{"name":"OpenDebitAccount","namespace":"Banking.Accounts","route":"/api/accounts/open-debit-account","type":"Banking.Accounts.OpenDebitAccount","documentationSummary":"Opens a debit account."}]
```

This example is illustrative. Use `jq` or another JSON tool to pick fields:

```bash
# Routes of all commands in one namespace
cratis arc commands list -o json-compact \
  | jq -r '.[] | select(.namespace == "Banking.Accounts") | .route'

# Command names only, one per line
cratis arc commands list -q
```

## Errors

On failure the command prints the error and a hint to stderr and returns a non-zero exit code. Check the exit code in scripts.

| Situation | Exit code |
|---|---|
| The application cannot be reached. | `2` (`connection_error`) |
| The application answers with a non-success status, such as `401`, `403` or `404`. The message is `Arc application returned <status>`. | `3` (`server_error`) |

The CLI sends no credentials and skips TLS certificate validation, so use it against an application you trust. A `401` or `403` suggests the catalog requires authentication, which the CLI cannot provide. A `404` suggests the catalog is not mapped. In Arc's C# host, access depends on the environment and the application's discovery settings; see [Arc introspection](/arc/backend/csharp/introspection/) and the [cratis arc overview](index.md).

## Examples

```bash
# List commands using the resolved URL
cratis arc commands list

# List commands from a specific URL
cratis arc commands list --url https://myapp.local:5001

# Output as compact JSON
cratis arc commands list -o json-compact
```
