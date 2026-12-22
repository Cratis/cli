---
title: Install Cratis AI guidance with the Cratis CLI
description: Install shared Cratis AI rules and skills in a repository with the Cratis CLI, connect your coding agents, and review updates before applying them.
---

<a id="cratis-ai"></a>

`cratis ai` installs shared development guidance from [Cratis AI](https://github.com/Cratis/AI) into your
repository. Use it to give your coding agents the Cratis rules and skills that match what you are
building, without maintaining a separate set for each tool.

The shared content lives in `.cratis/ai/`. Claude Code, Codex, Copilot, Cursor, OpenCode and pi look for
instructions in different places, so the CLI creates an adapter for each selected agent. These
adapters link back to the shared content. Updating that content changes the guidance those agents
read; you do not have to update a copy for each one.

## Commands

```bash
cratis ai install         # choose what this repository needs, and install it
cratis ai update          # re-synchronize the choice already recorded
cratis ai status          # what is configured, installed, available, and locally modified
cratis ai profiles list --all # every profile the corpus offers (plain "list" shows the recommended ones)
cratis ai migrations list # find guidance for upgrading across a Cratis major version
cratis ai uninstall       # remove unchanged Cratis-managed content
cratis ai test            # opt-in: run conformance fixtures against installed AI harnesses
cratis ai usage           # local: cost, loops and handoffs from agent session logs
```

Run `install` once per repository and use `update` for later guidance changes. If a Cratis template
already supplied `.cratis/ai.json`, start with `update`; the selection is already recorded. To check
how installed agents follow the guidance, see [Test AI conformance](test.md).

## `cratis ai install`

Installs the corpus into the current repository and records your selection in `.cratis/ai.json`.

### What it writes

```text
.cratis/
├── ai.json                  your selection — commit this
├── ai.manifest.json         what Cratis installed, with hashes — commit this
└── ai/
    ├── rules/               always-on and path-scoped rules
    ├── skills/              on-demand skills
    ├── agents/              subagent definitions
    ├── prompts/             slash commands and prompts
    ├── hooks/               enforcement scripts
    └── harnesses/<name>/    harness-specific content, e.g. pi extensions, Cursor rules

AGENTS.md, CLAUDE.md        links to the project instruction index or shared rules
.claude/ .cursor/ .github/  native adapters, each linking into .cratis/ai/
.opencode/ .pi/ .agents/ .codex/
```

Guidance adapters are symbolic links into `.cratis/ai/`, not copies. Copilot's `.github/instructions` links to `.cratis/ai/harnesses/copilot/instructions` when the selected corpus supplies native `*.instructions.md` files; older corpora fall back to `.cratis/ai/rules`. In the same way, pi's `.pi/agents` links to `.cratis/ai/harnesses/pi/agents` when the corpus supplies pi-native agent adapters, whose tool names any pi agent loader understands; older corpora fall back to the canonical `.cratis/ai/agents`, whose Claude-style tool names only Cratis' own pi subagent loader translates. OpenCode's `.opencode/agents` follows the same pattern with `.cratis/ai/harnesses/opencode/agents`. `cratis ai update` relinks an unchanged Cratis-owned link when its target changes. A harness is linked only to what the selected corpus carries: when a corpus no longer ships a directory such as agents or prompts, `cratis ai update` removes the unchanged links Cratis created into it along with the files, and reports a managed file you edited as a conflict instead of removing it. Directories that removal leaves empty, inside `.cratis/ai` and the harness directories that held Cratis links, are removed too; a directory that still holds any file of yours is kept. A user-owned file already sitting at one of those paths is left exactly as it is — install never replaces your own content.

The hooks below check shell commands and file edits made with the harness's own tools. File edits are checked from corpus 8.58.0;
with an older corpus, the hooks check shell commands only. No hook runs the quality gate at the end of a turn, and none checks files
that an MCP tool writes.

When the corpus supplies a Codex hook adapter, `cratis ai install` and `cratis ai update` link `.codex/hooks.json` to
`.cratis/ai/harnesses/codex/hooks.json`. Codex asks you to review and trust the hook before it runs, and again when an update adds a
hook. The hooks check shell commands and every file an `apply_patch` call touches. They need Node and Git and must run in a Git working
tree. If Codex cannot launch a hook, it does not block the command or patch. If your repository already owns `.codex/hooks.json`, the CLI keeps it and
warns on each install or update that the Cratis shell-command guards are not active.

When the corpus supplies a Copilot hook adapter, `cratis ai install` and `cratis ai update` link `.github/hooks/cratis-ai.json` to
`.cratis/ai/harnesses/copilot/hooks.json`. Trust the repository folder in GitHub Copilot CLI to load the hook (`--trust-folder` in prompt
mode). The hook checks shell commands and the `create`, `edit` and `apply_patch` file tools. It is not enforced on Windows. It needs Node and Git; if either is missing, Copilot denies
every tool call where the hook runs. If Copilot's 30-second hook timeout expires, it lets the call run. If your repository already
owns `.github/hooks/cratis-ai.json`, the CLI keeps it and warns that the Cratis shell-command guards are not active.

For Cursor, the CLI links `.cursor/hooks.json` to `.cratis/ai/harnesses/cursor/hooks.json` when the corpus supplies it. Cursor
runs the hooks in trusted workspaces. The hooks check shell commands, file writes and file deletions. They are not enforced on Windows. They need
Node; if Node is missing, or a hook fails or times out, Cursor blocks the command or file edit. If your repository already owns `.cursor/hooks.json`, the
CLI keeps it and warns that the Cratis shell-command guards are not active.

For OpenCode, the CLI links `.opencode/plugins/cratis-ai.js` to `.cratis/ai/harnesses/opencode/plugins/cratis-ai.js` when the
corpus supplies it. Your own plugins in that directory are left alone. The plugin checks the shell commands the agent runs and
its file edits, writes and patches. It is not enforced on Windows. Keep a POSIX shell configured in OpenCode: the guards can misread PowerShell commands and allow
them. If the plugin cannot load, or you start OpenCode with `--pure`, commands and file edits run unchecked. If your repository already owns
`.opencode/plugins/cratis-ai.js`, the CLI keeps it and warns that the Cratis shell-command guards are not active.

In every harness, the guards protect against mistakes. They are not a security boundary that a determined agent
cannot pass.

When the CLI splits project instructions into separate concerns, it generates an index at
`.cratis/ai/rules/project.md`. The index directs agents to read `.cratis/ai/rules/general.md` first,
then the project concerns. Project concerns still override conflicting shared guidance. Run
`cratis ai update` to add the shared rule reference to an older generated index.

### Repository-owned skills

A harness skills path that is a real folder, such as `.agents/skills` or `.claude/skills`, belongs to your repository. `cratis ai install`, `update` and `uninstall` never modify or remove that folder or anything in it of yours, with or without `--force` or `--dry-run`. Instead of replacing the folder with a link, Cratis links each managed skill into it, for example `.agents/skills/<name>` to `.cratis/ai/skills/<name>`, and records those links in `.cratis/ai.manifest.json`. If the folder holds a skill with the same name as a managed skill, Cratis reports a warning, keeps your skill and does not link the managed one.

When `.agents/skills` is such a folder and Codex is selected, the other selected harnesses link their skills path to `.agents/skills` instead of `.cratis/ai/skills`, so every harness sees both your skills and the managed ones. Without Codex selected, a real `.agents/skills` folder is left alone and the other harnesses link to `.cratis/ai/skills` as before; make a harness's own skills path a real folder to keep skills there.

To migrate an existing installation, replace the `.agents/skills` link with a folder holding your skills and run `cratis ai update`. A skills path that is a link to somewhere else, or a plain file, is still refused as a conflict. An older CLI does not know these links: it reports the installation metadata as invalid in `status` and lists the folder as a conflict in `update`, without changing your files.

Selected profiles can also supply MCP servers. [Screenplay MCP](../reference/screenplay-mcp.md) uses native project configuration entries, **not symlinks**: unrelated server definitions, comments, and settings remain intact. Every server in the corpus `mcp-servers.json` whose profiles intersect the selected profiles is registered in each managed harness configuration (`.mcp.json`, `.vscode/mcp.json`, `.cursor/mcp.json`, `.codex/config.toml`, OpenCode), using the descriptor's `command`, `args` and optional `env` exactly as declared; deselecting a profile or uninstalling removes only the unchanged entries the CLI wrote. If you already have an entry with the same server id, the CLI reports a conflict and leaves it alone: rename or remove your entry, or set `mcpServers.<id>.enabled` to `false` in `.cratis/ai.json`. The Pi `cratis-mcp` extension supports only Screenplay, so other servers are reported as unsupported for Pi. Screenplay must launch the bundled `cratis screenplay mcp` command: a corpus descriptor that changes its executable or arguments is rejected before installation writes anything. A selected server that cannot be registered (a transport other than `stdio`, an incomplete descriptor, an id outside `[A-Za-z0-9_-]+`, a duplicate id, or a non-string `env` value) is skipped with a message in `unsupportedMcpServers` while the other servers install; malformed entries of unselected profiles are ignored. Any `1.x` descriptor `schemaVersion` is accepted and unknown fields are ignored; another major version registers no MCP servers and reports one message. Install/update creates the selected empty model directory (normally `.cratis/screenplay`), but does not start the server or create source files. Unsupported MCP adapters are named in `unsupportedMcpServers`; guidance installation does not imply every host has MCP support.

Agents follow the selected profiles' `agents` lists in the corpus profile catalog. A profile that omits the list installs every agent; `[]` installs none; the result is the union across the selected profiles and their composed profiles, so one omission installs all. A name the corpus does not contain, or a list that is not an array of names, is reported as a warning and the install still succeeds. Deselecting an agent on update removes its files and links, and reports an edited one as a conflict. The `cratis/modeling/screenplay-stage` profile installs no agents.

Commit all of it, including the installed `.cratis/ai/` tree, so everyone on the team and every CI run gets identical guidance.

The CLI reads `schemaVersion`, `harnesses`, `profiles`, `languages`, `mcpServers`, and `plugins` in `.cratis/ai.json`. Install and update keep the `plugins` section and any extension-owned sections, such as an update policy, unchanged.

### Third-party plugins

Add a `plugins` array to `.cratis/ai.json` to install third-party skills alongside Cratis skills:

```json
"plugins": [
  { "name": "acme", "source": "https://github.com/acme/agent-skills.git", "ref": "v1.2.0", "path": "plugins/acme", "skills": ["review"] },
  { "name": "team", "source": "./tools/ai-plugin" }
]
```

- `name` identifies the plugin. Use a unique lowercase name with letters, digits, and hyphen-separated words.
- `source` points to a Git repository (`https://`, `ssh://`, `file://`, or `user@host:path`) or a folder below the project root starting with `./`. Use `file://` for a local Git repository outside the project. Configure authentication through Git; do not put credentials in plugin URLs.
- `ref` selects a Git branch, a tag, or a full commit hash (40 hexadecimal characters, or 64 for a SHA-256 repository). Omit it for the default branch. Every `cratis ai install` and `cratis ai update` fetches a branch or tag again. When a tag now points to a different commit than the installed revision, install and update stop and change nothing; `--accept-moved-tags` takes the new content. Pin a commit to keep them fixed. A shortened hash is read as a branch or tag name. Pinning a commit needs a Git host that allows fetching a commit by hash, as GitHub does.
- `path` selects a folder relative to the source root. Omit it when `skills/` is at the root.
- `skills` selects skill names. Omit it to install every skill with a `SKILL.md`.

The CLI copies plugin skills into `.cratis/ai/skills/` for the configured harnesses. Commit them with the rest of `.cratis/ai/`. Cratis skill names take precedence; if two plugins supply the same skill, the first plugin wins. The CLI warns about skipped links and unsupported forms such as agents, commands, hooks, prompts, and MCP configuration. It does not follow plugin links or run plugin content. If a plugin cannot be fetched or validated, synchronization stops before changing the project.

`cratis ai status` lists installed plugins, their resolved revisions, and their installed skills. When plugins are installed, the manifest needs a CLI that understands them. CLI 3.120.0 to 3.183.0 stop with a message to run `cratis update` and change nothing, even with `--force`. Versions before 3.120.0 report a conflict and change nothing, but `--force` removes the plugin skills. A synchronization that installs plugins writes a journal those CLIs refuse while it is interrupted, so they cannot adopt its plugin skills either. A manifest written by CLI 3.183.0 is marked after the next `cratis ai update` with a newer CLI. The standalone `@cratis/pi` package does not install plugin skills.

### Choosing a selection

Choose profiles for the work this repository does and harnesses for the coding agents you use. A
harness is the agent tool that loads the guidance, such as Claude Code or Codex. The optional language
selection narrows which language-specific guidance is installed.

Run `cratis ai profiles list` to see the profiles the corpus recommends and what each is for, and
`cratis ai profiles list --all` to see every profile it offers.

| Dimension | What it selects | Required |
|---|---|---|
| `profiles` | Which body of guidance applies — the important decision | Yes |
| `harnesses` | Which coding agents get an adapter | Yes |
| `languages` | Narrows the languages composed by the selected profiles | No |

Pick profiles based on what you are building:

- **`cratis/application`** — build an application on Cratis: model a business flow, implement its backend and UI slices, run and diagnose them.
- **`cratis/engineering`** — change a Cratis platform repository: follow its library contracts, verify the change and prepare the PR and release note.

```bash
cratis ai install --profiles cratis/application --harnesses pi --languages csharp,typescript
cratis ai install --profiles cratis/engineering --harnesses pi --languages csharp,typescript
```

An application repository needs the application profile to receive the slice guidance. The
engineering profile targets the platform's implementation instead; its rules do not substitute for
the application architecture rules.

Those two are the profiles the interactive prompt and `cratis ai profiles list` show. The narrower
profiles from earlier releases, such as `cratis/application/csharp`, `cratis/engineering/csharp` and
`cratis/documentation`, remain valid: an existing `.cratis/ai.json` keeps working unchanged, and you
can still pass any of them to `--profiles`.

Selecting an extra harness creates an adapter for that tool. You can select all supported harnesses
when contributors use different agents.

Omit `languages` to install guidance for every language composed by your selected profiles. Setting
`csharp,typescript` narrows that selection: a Kotlin or Elixir rule composed by the same profile is
skipped. Use the filter when the repository only needs guidance for particular languages.

The same selection applies inside a skill. A reference file named for a language, such as
`references/kotlin.md` or `references/kotlin-coroutines.md`, is installed only when that language is
selected. Selecting `react` also installs the TypeScript references. References with any other name
are always installed, and narrowing the selection on `update` removes the references that no longer
apply.

### Interactive and non-interactive

In a terminal, each dimension is a multi-select prompt:

```bash
cratis ai install
```

When input is redirected — CI, scripts, an agent — prompting is impossible, so `--profiles` and `--harnesses` must be passed. `--languages` may be omitted, which means unconstrained:

```bash
# An application repository, all harnesses
cratis ai install \
  --harnesses claude,codex,copilot,cursor,opencode,pi \
  --profiles cratis/application \
  --languages csharp,typescript

# A Cratis platform repository, pi only
cratis ai install --harnesses pi --profiles cratis/engineering --languages csharp,typescript

# Deterministic and offline: read the corpus from a local checkout
cratis ai install --harnesses pi --profiles cratis/application --source ../AI
```

### Options

| Option | Description |
|---|---|
| `--profiles <NAMES>` | Comma-separated profiles. Required when input is redirected. |
| `--harnesses <NAMES>` | Comma-separated harnesses: `claude`, `codex`, `copilot`, `cursor`, `opencode`, `pi`. Required when input is redirected. |
| `--languages <NAMES>` | Comma-separated languages. Optional; omitting it applies no language constraint. |
| `--source <PATH>` | Read the corpus from a local checkout of Cratis/AI instead of downloading the published one. Use it to pin a revision, work offline, or make a CI run deterministic. Falls back to `CRATIS_AI_SOURCE`, then to the published download. |
| `-f\|--force` | Replace or remove Cratis-managed files that were edited locally. Without it, a modified managed file is reported and nothing is written. |
| `--dry-run` | Report the changes that would be made and write nothing. The output is the same shape as a real run, so `--output json` works unchanged. |
| `--accept-moved-tags` | Take a plugin's new content when its tag now points to a different commit than the one installed. Without it, the run stops and writes nothing. |

Shell completion for the three selection options retains earlier comma-separated choices and suggests the next value without repeating one already chosen. It reads an installed local `.cratis/ai/manifest.json` or `profile-catalog.json`; without one it offers a small offline set of common choices. These are suggestions, not the authoritative set of choices in the source corpus. Pressing Tab never downloads the corpus.

### Templates come preconfigured

The [Cratis `dotnet new` templates](https://www.cratis.io/templates/) ship a `.cratis/ai.json` with the right profiles, languages and harnesses already chosen, and `dotnet new` prints a reminder. If you scaffolded from a template, skip `install` — the selection exists already — and run:

```bash
cratis ai update
```

## `cratis ai update`

Re-synchronizes using the selection already in `.cratis/ai.json`, so it takes no dimension options. Run it to pick up a newer corpus. To change the selection, run `install` again.

Update restores missing Cratis-managed files, adapter links and MCP entries recorded in the manifest, including an MCP entry whose configuration file is missing. These appear as `Restored` in the report and do not require `--force`, so you can run update in a fresh clone without recreating gitignored adapters by hand.

A managed file that exists with local edits still blocks the update until you pass `--force` or restore its installed content. An existing MCP entry with local edits always blocks the update, even with `--force`. Accepts `--source`, `--force`, `--dry-run` and `--accept-moved-tags`.

### Seeing what an update will do first

An update takes whatever the source currently holds; the installed revision does not pin future
updates. Use `--dry-run` to review the proposed changes without writing them:

```bash
cratis ai update --dry-run
```

The report is the same `actions` and `conflicts` the real run produces, plus `dryRun: true`, so it can be diffed or piped. The one conflict a dry run cannot predict is a script that must become executable when you are not allowed to change its file mode: checking that would touch the file.

```bash
cratis ai update --dry-run --output json | jq -r '.actions[]'
```

It is available on `install` and `uninstall` too. On `uninstall` it lists what would be removed without removing it.

### Knowing when an update is waiting

When you run a `cratis` command interactively in a directory with Cratis AI installed, the CLI may ask GitHub in the background how the commit recorded in `.cratis/ai.manifest.json` compares with the default branch of Cratis/AI. If an answer arrives in time, the command may be followed by:

```text
↑ Cratis AI update available: 12 new commits since cc9c631 - run 'cratis ai update'
```

The corpus has no version number, so the hint counts commits. It appears only when the installed commit is one the default branch has moved past. A commit from a local checkout that is not on GitHub, from another branch, or ahead of the default branch never produces it; `cratis ai status` still compares revisions directly.

The check reads `.cratis/ai.json` and `.cratis/ai.manifest.json`, changes nothing in the repository, and records its answer in the CLI's own update cache, `~/.cratis/version-check.json`, on the same schedule as the CLI's update check, keyed by the installed commit so another installation is always compared on its own. It is skipped when `CRATIS_AI_SOURCE` points at a local checkout, when the installed revision is not a Git commit, for `cratis ai install`, `update` and `uninstall`, and wherever the CLI's own update hint is skipped. `CRATIS_NO_UPDATE_CHECK` switches it off; see [Global Options](../reference/global-options.md#update-hints-and-cratis_no_update_check).

## `cratis ai status`

Read-only. Shows the configured profiles, harnesses and languages, the revision installed here, the revision available from the source, whether an update is available, and any managed file modified locally. Exits non-zero when local modifications exist, which makes it usable as a CI check that guidance has not drifted.

```bash
cratis ai status --output json
```

## `cratis ai profiles list`

Read-only. When the corpus recommends starting points, the table lists those with what each is for; `--all` lists every public and engineering profile with its catalog, languages and composed-profile count. `--output json` always lists every profile, with its full `id` and `catalog` values, `languages` and `composes` arrays, and `description` and `featured` when the corpus supplies them. `--source` and `CRATIS_AI_SOURCE` select the corpus just as they do for `install`.

```bash
cratis ai profiles list --output json
```

## `cratis ai migrations`

Use migration profiles temporarily while upgrading a Cratis package across major versions. Run these
commands from the repository root:

```bash
cratis ai migrations list
cratis ai migrations add cratis/migrate/arc-24-to-25
# After completing and verifying the upgrade:
cratis ai migrations remove cratis/migrate/arc-24-to-25
```

`list` is read-only. It marks a profile as relevant when one of its packages is declared at the
profile's starting major in `Directory.Packages.props`, a `.csproj` file, or `package.json`
(`dependencies` or `devDependencies`). Detection reads version declarations without running
MSBuild or restoring packages. It recognizes literal versions and npm `^` or `~` prefixes; it
does not resolve variables, imports, or arbitrary version ranges. Use `--output json` for the
`relevant` boolean, or `--output plain` for the profile ID and relevance separated by a tab.

`add` and `remove` accept multiple space-separated `cratis/migrate/*` IDs. `remove --all` removes
every selected migration profile and cannot be combined with IDs. Both commands require an existing
`.cratis/ai.json` and resynchronize like `update`, keeping the non-migration profiles, harnesses, and
languages. Both support `--dry-run` and `--force`. All three commands accept `--source` or
`CRATIS_AI_SOURCE`, like `install`.

`status` and `update` print one hint on standard error when a migration is relevant, without
installing it or changing the JSON output. Migration profiles are not shown in the interactive
installer. When a saved migration profile is retired from the corpus, synchronization drops it with
a warning. Other unknown profile IDs still fail.

## `cratis ai uninstall`

Removes Cratis-managed files and the harness adapters Cratis created, preserving user-owned files. Modified managed corpus files are reported as conflicts; `--force` removes those files anyway. MCP entries are stricter: changed owned entries and foreign entries are never overwritten or removed by `--force`. Model directories and their contents are retained. Use `--dry-run` to list what would be removed first. A skills folder your repository owns is kept; only the per-skill links Cratis created in it are removed.

## How update and uninstall stay precise

Every installed file carries a managed marker, and `.cratis/ai.manifest.json` records each file's source and content hash. That is what lets `update` and `uninstall` distinguish their own files from yours, act only on Cratis-installed content, and detect a local edit rather than silently overwriting it.

Installation metadata must describe canonical managed paths and supported harness adapters. Invalid metadata stops the command with exit code 10, including a dry run; `--force` does not bypass validation or replace an adapter you changed. Restore trusted installation metadata or start from a clean installation rather than editing the manifest to adopt existing files.

Supported historical adapter layouts remain valid for status, update and uninstall, even when the recorded corpus includes newer adapters. Update reconfigures an unchanged historical link to the current layout. Project-owned `.cratis/ai/rules/project.md` and everything under `.cratis/ai/rules/project/` must never be recorded as managed corpus files, including case variants.

When migrating a legacy `PROJECT.md`, every generated concern filename is checked before any files are written. A heading such as `## Aux`, `## Con` or `## Nul` would produce a reserved device filename, so migration stops without creating a partial concerns directory. Rename the heading and retry.

A managed file's execute bit follows the corpus: a file the corpus ships as executable, or that starts with a shebang, is made executable for everyone who can read it, and any other managed file has its execute bits removed. Run `cratis ai update` to repair scripts an older CLI installed without their execute bit.

Executable scripts keep their shebang on the first line, with the managed comment immediately after it. If an older CLI installed a JavaScript hook with the marker above its shebang, update the CLI and run `cratis ai update` to regenerate it. Unchanged managed files need no `--force`; do not repair the installed hook by hand.

## Troubleshooting

| Condition | Result |
|---|---|
| `No .cratis/ai.json exists` from `update`, `status`, `migrations add`, or `migrations remove` | Exit code `10` (`unexpected_error`). The repository has no selection yet — run `cratis ai install`. |
| Unknown harness, profile or language passed to `install` | Exit code `5` (`validation_error`) with a message naming the value the corpus does not offer. Run `install` interactively to choose from what the corpus offers. |
| `--profiles` or `--harnesses` missing from `install` with input redirected | Exit code `5` (`validation_error`) with a message that the option is required when input is redirected. Nothing is downloaded. |
| Successful `migrations list`, `add`, or `remove` | Exit code `0`. |
| Missing migration IDs, non-migration IDs, an unavailable ID passed to `migrations add`, or `remove --all` combined with IDs | Exit code `5` (`validation_error`); the saved selection is unchanged. |
| Modified managed files, or a user-owned path in the way (other than a real folder at a skills path, which is kept), without `--force` | Exit code `5` (`validation_error`), a conflict report, and no file changes. |
| An installed script must become executable, but its mode cannot be changed (another user owns it, or the file system refuses every mode change) | Conflict report, and no files are changed. `--force` does not help: the file's owner runs the update, or the project moves to a file system that keeps file modes. |
| The file system ignores mode changes, or refuses to make a script executable while allowing its current mode to be set again | The update completes and lists each script it could not make executable under `warnings`. Run those scripts through their interpreter (`bash`, `node`). |
| `status` reports `updateAvailable` but `update` changes nothing | The corpus revision moved without changing any file this selection receives. |
