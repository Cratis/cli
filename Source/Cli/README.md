# Cratis Chronicle CLI

The `cratis` CLI is a command-line tool for inspecting and managing a running Chronicle kernel. It connects over gRPC and provides commands for event stores, observers, projections, read models, and more.

## Installation

The CLI requires [.NET 11 SDK](https://dotnet.microsoft.com/download). Clone the repository and build from source:

```bash
git clone https://github.com/Cratis/cli.git
cd cli
dotnet build Source/Cli/Cli.csproj
```

Run directly with `dotnet run`:

```bash
dotnet run --project Source/Cli/Cli.csproj -- <command> [options]
```

Or build a self-contained binary and add it to your `PATH`:

```bash
dotnet publish Source/Cli/Cli.csproj -c Release -r linux-x64 --self-contained -o ~/.local/bin/cratis
# On macOS
dotnet publish Source/Cli/Cli.csproj -c Release -r osx-x64 --self-contained -o /usr/local/bin/cratis
```

## Connecting to a Server

By default the CLI connects to `chronicle://localhost:35000` (the standard development port). The connection string is resolved in the following order:

1. `--server <CONNECTION_STRING>` flag on a `chronicle` command
2. `CHRONICLE_CONNECTION_STRING` environment variable
3. `server` in the current [context](#configuration)
4. `chronicle://localhost:35000` (built-in default)

```bash
# Explicit flag
cratis chronicle event-stores list --server chronicle://myhost:35000

# Environment variable
export CHRONICLE_CONNECTION_STRING=chronicle://myhost:35000
cratis chronicle event-stores list

# Persist in the current context
cratis context set-value server chronicle://myhost:35000
```

## Global Options

These options are available on every command:

| Option | Description | Default |
|--------|-------------|---------|
| `-o, --output <FORMAT>` | Output format: `table`, `plain`, `json`, or `json-compact` | `auto` |

The `--server <CONNECTION_STRING>` option (see [Connecting to a Server](#connecting-to-a-server)) is available on commands that connect to Chronicle, such as the `chronicle` commands, `version`, `get-started`, `screenplay conform-namespace` and `context create`.

The `default` event store and `Default` namespace listed in the option tables below are fallbacks: when `--event-store` or `--namespace` is omitted, the active context's values are used first.

**Output format auto-detection:**
- `table` — rich tables with borders and colors (interactive terminal)
- `plain` — tab-separated output (when `NO_COLOR` environment variable is set)
- `json-compact` — compact JSON; used in AI agent environments (Claude Code, Cursor, Windsurf) — same content as `json` without whitespace overhead
- `json` — indented JSON (when stdout is redirected / piped)

## Configuration

The CLI keeps named contexts in `~/.cratis/config.json`. Each context holds the defaults for one Chronicle server, and commands use the current context unless a flag or environment variable overrides it.

| Key | Description |
|-----|-------------|
| `server` | Chronicle server connection string |
| `event-store` | Default event store name |
| `namespace` | Default namespace name |
| `client-id` | Client ID for client-credentials authentication |
| `client-secret` | Client secret for client-credentials authentication |

```bash
# Set defaults in the current context so you don't have to repeat flags
cratis context set-value server chronicle://myhost:35000
cratis context set-value event-store my-app
cratis context set-value namespace production

# Create a context for another server and switch to it
cratis context create staging --server chronicle://staging:35000
cratis context set staging

# List contexts and show the current one
cratis context list
cratis context show

# Print the path to the configuration file
cratis context path
```

## Commands

### `event-stores`

```bash
cratis chronicle event-stores list
```

Lists all event stores registered with the Chronicle kernel.

---

### `namespaces`

```bash
cratis chronicle namespaces list [options]
```

Lists namespaces within an event store.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |

---

### `event-types`

```bash
cratis chronicle event-types list [options]
```

Lists all registered event types.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |

---

### `events`

#### `events get`

```bash
cratis chronicle events get [options]
```

Retrieves events from an event sequence.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--sequence <ID>` | Event sequence ID | `event-log` |
| `--from <NUMBER>` | Starting sequence number | `0` |
| `--to <NUMBER>` | Ending sequence number (inclusive) | _(end)_ |
| `--event-source-id <ID>` | Filter by event source ID | _(all)_ |

**Examples:**

```bash
# Get all events from the default event log
cratis chronicle events get

# Get events 100–200 from a specific event store
cratis chronicle events get -e my-app --from 100 --to 200

# Get all events for a specific aggregate instance
cratis chronicle events get --event-source-id order-42
```

#### `events tail`

```bash
cratis chronicle events tail [options]
```

Returns the highest used sequence number (tail) of an event sequence. This is not a total count because sequence numbers can have gaps.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--sequence <ID>` | Event sequence ID | `event-log` |

---

### `streams closed`

Requires Chronicle 19.39.0 or later.

#### `streams closed list`

```bash
cratis chronicle streams closed list [options]
```

Lists closed scopes with their dimensions, origin (`CompleteStream` or `ClosingEvent`), owning constraint (`closedBy`), sequence number and closing time. Supports table, plain and JSON output. The query is not paged; use dimensions to narrow large sequences.

| Option | Description | Default |
|--------|-------------|---------|
| `--sequence <ID>` | Event sequence name | `event-log` |
| `--event-source-id <ID>` | Event source identifier dimension | Unset |
| `--event-source-type <TYPE>` | Event source type dimension | Unset |
| `--event-stream-type <TYPE>` | Event stream type dimension | Unset |
| `--event-stream-id <ID>` | Event stream identifier dimension | Unset |

Also accepts `--event-store` and `--namespace`, defaulting to the active context's values.

#### `streams closed reopen`

```bash
cratis chronicle streams closed reopen --event-source-id order-42 --reason "Closed the wrong order"
```

Repairs only an exact manual closure. Accepts the same sequence and dimension flags, but requires at least one dimension and a non-empty `--reason <TEXT>`. Supply all and only the closure's dimensions. Prompts for confirmation unless `--yes` is given; non-interactive use requires `--yes`.

Requires an authenticated principal with a subject. Records the reason and actor in a `StreamScopeReopened` system event before removing the closure. An event-driven closure is refused: append one of the owning constraint's `ReopenedBy` events instead. No exact match, server rejection and unsupported RPCs return non-zero. Other covering closures may still prevent appends after a successful repair.

---

### `observers`

Observers include reactors, reducers, and projections.

#### `observers list`

```bash
cratis chronicle observers list [options]
```

Lists all observers registered in an event store/namespace.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| _(output field)_ `isQuarantined` | Indicates whether the observer is quarantined | |

#### `observers replay`

```bash
cratis chronicle observers replay <OBSERVER_ID> [options]
```

Replays an observer from the beginning of its event sequence.

| Argument / Option | Description | Default |
|-------------------|-------------|---------|
| `<OBSERVER_ID>` | The observer ID _(required)_ | |
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--sequence <ID>` | Event sequence ID | `event-log` |

#### `observers fast-forward`

```bash
cratis chronicle observers fast-forward <OBSERVER_ID> [options]
```

Fast forwards an observer to the end of its event sequence. Every event the observer has not yet handled is skipped without being observed and its failed partitions are discarded. State the observer has already built is kept, so use `replay` instead when read models must be rebuilt. Requires Chronicle 19.56.0 or later.

| Argument / Option | Description | Default |
|-------------------|-------------|---------|
| `<OBSERVER_ID>` | The observer ID _(required)_ | |
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--sequence <ID>` | Event sequence ID | `event-log` |

#### `observers replay-partition`

```bash
cratis chronicle observers replay-partition <OBSERVER_ID> <PARTITION> [options]
```

Replays a single partition of an observer from its beginning. Use it to have a reactor handle that partition's events again; its side effects can repeat. It is not a way to repair a read model: use `replay` for that.

| Argument / Option | Description | Default |
|-------------------|-------------|---------|
| `<OBSERVER_ID>` | The observer ID _(required)_ | |
| `<PARTITION>` | The partition key _(required)_ | |
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--sequence <ID>` | Event sequence ID | `event-log` |

#### `observers retry-partition`

```bash
cratis chronicle observers retry-partition <OBSERVER_ID> <PARTITION> [options]
```

Retries a failed partition of an observer without full replay.

Same arguments and options as `replay-partition`.

#### `observers retry-failed-partitions`

```bash
cratis chronicle observers retry-failed-partitions <OBSERVER_ID> [options]
```

Retries every failed partition of an observer in one operation. The kernel recovers a bounded batch of partitions at a time; the command returns once recovery is started and reports how many partitions were failed (requires Chronicle 19.80.0 or later).

Same arguments and options as `replay`.

#### `observers clear-partition-quarantine`

```bash
cratis chronicle observers clear-partition-quarantine <OBSERVER_ID> <PARTITION> [options]
```

Clears the quarantine of one failed partition, resets its retry budget and starts a retry (requires Chronicle 19.29.0 or later). A retry re-runs the handler.

Same arguments and options as `replay-partition`, plus:

| Option | Description |
|--------|-------------|
| `--no-retry` | Do not retry immediately; the partition is retried on its normal retry schedule |

#### `observers clear-quarantine`

```bash
cratis chronicle observers clear-quarantine <OBSERVER_ID> [options]
```

Clears quarantine for a quarantined observer. Observer-level only; use `clear-partition-quarantine` for individually quarantined partitions.

| Argument / Option | Description | Default |
|-------------------|-------------|---------|
| `<OBSERVER_ID>` | The observer ID _(required)_ | |
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--sequence <ID>` | Event sequence ID | `event-log` |

---

### `failed-partitions`

```bash
cratis chronicle failed-partitions list [options]
```

Lists observer partitions that are currently in a failed state.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |

---

### `recommendations`

The Chronicle kernel may issue recommendations (e.g. "replay this projection after a schema change"). These commands let you inspect and act on them.

#### `recommendations list`

```bash
cratis chronicle recommendations list [options]
```

Lists pending recommendations.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |

#### `recommendations perform`

```bash
cratis chronicle recommendations perform <RECOMMENDATION_ID> [options]
```

Carries out a recommendation.

| Argument | Description |
|----------|-------------|
| `<RECOMMENDATION_ID>` | The recommendation GUID _(required)_ |

#### `recommendations ignore`

```bash
cratis chronicle recommendations ignore <RECOMMENDATION_ID> [options]
```

Dismisses a recommendation without acting on it.

---

### `identities`

```bash
cratis chronicle identities list [options]
```

Lists identities known to the Chronicle kernel.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |

---

### `projections`

#### `projections list`

```bash
cratis chronicle projections list [options]
```

Lists all projection definitions.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |

#### `projections show`

```bash
cratis chronicle projections show <PROJECTION_ID> [options]
```

Shows the full projection declaration for a specific projection.

---

### `read-models`

#### `read-models list`

```bash
cratis chronicle read-models list [options]
```

Lists registered read model definitions.

| Option | Description | Default |
|--------|-------------|---------|
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |

#### `read-models instances`

```bash
cratis chronicle read-models instances <READ_MODEL> [options]
```

Paginates the stored instances of a read model.

| Argument / Option | Description | Default |
|-------------------|-------------|---------|
| `<READ_MODEL>` | Read model identifier _(required)_ | |
| `-e, --event-store <NAME>` | Event store name | `default` |
| `-n, --namespace <NAME>` | Namespace | `Default` |
| `--page <NUMBER>` | Page number (0-based) | `0` |
| `--page-size <SIZE>` | Instances per page | `20` |

---

## Scripting / CI Usage

When stdout is redirected the CLI automatically switches to JSON output, making it easy to process results with tools like `jq`:

```bash
# Count events and parse with jq
cratis chronicle events tail -e my-app | jq '.tailSequenceNumber'

# List all failed partitions as JSON
cratis chronicle failed-partitions list -e my-app -n production | jq '.[]'

# Suppress colour explicitly
cratis chronicle observers list -o plain
```

Set `CHRONICLE_CONNECTION_STRING` in your CI environment rather than passing `--server` on every command.

---

For a machine-readable description of all CLI capabilities (commands, options, connection info), use the `llm-context` command:

```bash
cratis llm-context
```

This outputs a JSON schema of the entire CLI surface — ideal for tool-use integration with AI agents.

---

### `llm-context`

```bash
cratis llm-context
```

Outputs a machine-readable JSON description of all CLI commands, options, and connection information. Designed for AI agents to discover CLI capabilities programmatically. Run `cratis llm-context --schema` for the JSON Schema of the output.

Every command carries two fields that tell an agent or guard whether it changes state:

| Field | Values | Meaning |
|---|---|---|
| `effect` | `read-only` | Observes only. |
| | `local` | Changes only the local machine: CLI configuration and contexts, cached credentials, working-directory files, shell configuration, installed tools, or local containers. |
| | `mutating` | Changes Chronicle server or store state without removing or resetting it. |
| | `destructive` | Removes or resets Chronicle server or store state. |
| `requiresConfirmation` | `true` / `false` | `true` when the command prompts in an interactive terminal and fails non-interactively unless `--yes` is given. |

`effect` is the strongest change the command can make. Treat any value other than `read-only`, including one added in a later version, as a state change. Every command declares its effect with `[CommandEffect]`; a command without one fails the build (`CRATISCLI001`).
