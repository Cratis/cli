---
title: LLM context
description: The cratis llm-context command prints a JSON catalog of CLI commands, arguments, options, state-change effects, and confirmation requirements.
---

`cratis llm-context` prints the CLI's command catalog as JSON for AI agents and tools: every command group, command, argument, and option, together with connection details, usage tips, and output-format guidance. `cratis init` embeds the same catalog in the `chronicle-cli` skill it installs.

## Command

```bash
cratis llm-context                                # the complete catalog
cratis llm-context --index                        # a compact list of groups and root commands
cratis llm-context --topic "chronicle observers"  # the catalog for one group or command path
cratis llm-context --full                         # the complete catalog, explicitly
cratis llm-context --schema                       # the JSON Schema that describes the catalog
```

For agents exploring the CLI, start with `--index` to find a group or root command, then use `--topic` to read its catalog entries, including effects and confirmation requirements. Quote a topic path that contains spaces.

The catalog, `--topic`, and `--schema` always print indented JSON, regardless of `--output`. `--index` prints text unless the resolved output format is `json` or `json-compact`; use `-o plain` to request text explicitly. Choose only one of `--index`, `--topic`, `--full`, or `--schema`.

## Command effects

Every command in the catalog carries an `effect` field that states the strongest change the command can make. Classify commands by this field instead of keeping a hand-maintained list of read-only commands; a new command cannot ship without declaring it.

| `effect` | Meaning | Examples |
|---|---|---|
| `read-only` | Observes only. Reads from the Chronicle server, an application, or local files and changes nothing. | `chronicle observers list`, `context show`, `screenplay validate`, `screenplay baseline check` |
| `local` | Changes only the local machine: CLI configuration and contexts, cached credentials, files in the working directory, shell configuration, installed tools, or local containers. Never changes server or store state. | `context set`, `chronicle login`, `init`, `ai install`, `screenplay baseline admit` |
| `mutating` | Changes Chronicle server or store state without removing or resetting existing state. | `chronicle users add`, `chronicle jobs stop`, `chronicle observers retry-partition`, `chronicle observers clear-partition-quarantine` |
| `destructive` | Removes or resets Chronicle server or store state. | `chronicle users remove`, `chronicle observers replay`, `chronicle recommendations perform` |

The value is the strongest effect the command can have. An option such as `--dry-run` can lower the effect of a single run, but never raise it. Caches the CLI keeps for itself, such as authentication tokens and update checks, do not count as an effect.

Treat every value other than `read-only` as a state change. `screenplay conform` checks source against an authored model without writing a recovered `.play` file, but declares `local` because its MSBuild source-loading pipeline may create intermediate build files. It uses check-specific exit codes (0 clean, 1 defects, 2 could not run/incomplete); see [Screenplay conformance](screenplay.md#cratis-screenplay-conform-model_root). `screenplay conform-namespace` is `read-only`: it reads Chronicle and exits 0 when the comparison ran, or 7 (drift) and 8 (inconclusive) with `--fail-on-drift`; see [Screenplay namespace conformance](screenplay.md#cratis-screenplay-conform-namespace-model_root).

## Confirmation

Every command also carries a boolean `requiresConfirmation` field. When it is `true`, the command asks for confirmation in an interactive terminal, and in a non-interactive environment it fails with a validation error unless you pass `--yes` (see [Global Options](global-options.md)).

```json
{
  "name": "remove",
  "description": "Removes a user from the Chronicle server. Destructive — prompts for confirmation unless --yes is specified.",
  "effect": "destructive",
  "requiresConfirmation": true,
  "arguments": [
    { "name": "<USER_ID>", "type": "guid", "description": "The unique identifier of the user to remove (positional)" }
  ]
}
```

`requiresConfirmation` is independent of `effect`: some `local` commands, such as `context delete` and `llm clear`, also ask first, and the interactive `chronicle workbench` confirms its actions in its own dialogs rather than through `--yes`.

## Inspect with bounded output

When an agent investigates, keep each request small and name a stopping point before starting.

- Prefer one `diagnose` sweep, one exact identifier or key, one small read-model page (`read-models instances <READ_MODEL> --page 0 --page-size 5`), or an event read that starts near the tail.
- `events get` has no limit or paging option. `--to` only trims what is printed; the CLI still retrieves everything from `--from` onward. Read `events tail` first and set `--from` close to it. See [Bound the retrieval](../chronicle/events.md#bound-the-retrieval).
- `projections list` and `read-models list` return definitions for the whole event store; `--namespace` does not narrow them. Use `-o plain` for large listings.
- Do not read the whole log, page through everything, expand across all event stores, or poll with `--watch` loops as a fallback when a lookup comes back empty.
- An empty result and a failed query are different. Check the exit code and, for `diagnose`, `checksComplete`, before concluding that nothing is there.

## Recovery needs approval

Classify commands by `effect`, then ask the person responsible before running anything that is not `read-only`. Commands such as `observers retry-partition`, `clear-partition-quarantine`, `replay-partition` and `replay` change Chronicle state, and a retry runs the handler again, including side effects outside Chronicle. `requiresConfirmation` and `--yes` are not approval. Do not pass `--yes` to get past a prompt. Approval covers one named action on one target. If a command is refused, report it instead of trying a broader recovery command. See [Fix a stuck observer](../scenarios/fix-a-stuck-observer.md).

## Stability

The default and `--full` print the same complete catalog. Scripts that need every command can pin `--full` explicitly.

The field names `effect` and `requiresConfirmation` and the four `effect` values are stable. Parse `effect` as a string and treat an unknown value as a state change, so a consumer stays safe if a value is added later. The rest of the catalog describes the CLI version that printed it. Refresh any stored copy, such as the one `cratis init` writes, after upgrading the CLI.
