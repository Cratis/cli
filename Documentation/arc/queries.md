---
title: arc queries list
description: List the query endpoints registered in a running Cratis Arc application with cratis arc queries list, including its options and output columns.
---

Lists the query endpoints registered in a running Arc application. It sends one `GET` request to `/.cratis/queries` and prints what the application reports. It does not execute any query.

## When to use it

- **Discovery.** Find the route and kind of a query without reading the application's source. Each row shows the name, the namespace, the HTTP `GET` route and the query type.
- **Debugging.** When a generated client gets a `404`, compare the route it calls with the route the running application registered. The `Type` column shows how the application reports each query, such as `ClientObservable`.
- **Scripting.** Export the catalog as JSON and feed it to other tools.

## Usage

```bash
cratis arc queries list [--url <URL>] [-o <FORMAT>] [-q]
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
| Name | The simple name of the query. |
| Namespace | The namespace of the query. |
| Route | The HTTP `GET` route registered for the query. |
| Type | The runtime type name of the query, as reported by the application. |
| Summary | The XML documentation summary of the query type. |

Example output (your queries, routes and summaries will differ):

```text
╭─────────────┬──────────────────┬─────────────────────────────┬──────────────────┬────────────────────────╮
│ Name        │ Namespace        │ Route                       │ Type             │ Summary                │
├─────────────┼──────────────────┼─────────────────────────────┼──────────────────┼────────────────────────┤
│ AllAccounts │ Banking.Accounts │ /api/accounts/all-accounts  │ ClientObservable │ Observes all accounts. │
╰─────────────┴──────────────────┴─────────────────────────────┴──────────────────┴────────────────────────╯
```

## JSON and scripting

The JSON formats print the catalog as an array with camelCase property names. They also include `fullyQualifiedName`, which the table does not show, and omit properties the application did not send.

```bash
cratis arc queries list -o json-compact
```

```json
[{"name":"AllAccounts","namespace":"Banking.Accounts","route":"/api/accounts/all-accounts","fullyQualifiedName":"Banking.Accounts.AccountQueries.AllAccounts","type":"ClientObservable","documentationSummary":"Observes all accounts."}]
```

This example is illustrative. Use `jq` or another JSON tool to pick fields:

```bash
# Routes of all observable queries
cratis arc queries list -o json-compact \
  | jq -r '.[] | select(.type == "ClientObservable") | .route'

# Query names only, one per line
cratis arc queries list -q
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
# List queries using the resolved URL
cratis arc queries list

# List queries from a specific URL
cratis arc queries list --url https://myapp.local:5001

# Output as compact JSON
cratis arc queries list -o json-compact
```
