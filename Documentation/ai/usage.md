---
title: Analyze local agent session usage
description: Report cost, repeated tool calls, handoffs, and human interventions from local pi session logs without sending or copying transcript text.
---

Run `cratis ai usage` to see where your agent sessions spent money and where they repeated work.
For example, to report sessions that started on or after October 1, 2026:

```bash
cratis ai usage --since 2026-10-01 --output json
```

The command reads pi session JSONL files (`.jsonl` and `.jsonl.gz`) recursively. It looks in
`~/.pi/agent/sessions` by default, uses `PI_CODING_AGENT_SESSION_DIR` when set, and prefers
an explicit `--path` over both. Claude Code and Codex transcripts are not supported yet;
files with their formats are counted as unrecognized.

## Options

| Option | What it does |
| --- | --- |
| `--path <DIR>` | Scan this directory instead of the configured or default session directory. |
| `--since <DATE>` | Include sessions that started at or after this UTC ISO date or date-time. A date alone starts at midnight UTC. |
| `--repeat-threshold <N>` | Report identical tool-and-argument pairs used at least `N` times in a session. Defaults to `5`; the minimum is `2`. |
| `--sessions` | Add a per-session index. Use JSON for the full set of session fields. |
| `--output <FORMAT>` | Choose `table`, `plain`, `json`, or `json-compact`. |

## Privacy

- Analysis is local. The command makes no network calls, skips startup update checks, and
  does not write files. Reports go to standard output and a missing-directory error goes
  to standard error.
- The report is aggregate by default. Only `--sessions` adds a per-session index with
  session and parent UUIDs, harness, lane, working directory with home shortened to `~`,
  timestamps, model names, costs, counts, tool names, argument hashes, and normalized
  `Owner/Repo#n` references.
- Prompt, tool-argument, and tool-output text never enters the report. Argument fingerprints
  use the first 12 lowercase hexadecimal digits of a SHA-256 hash, rather than the argument
  text. Tool names outside `A–Z`, `a–z`, `0–9`, `_`, `.`, `:`, and `-`, or not between
  1 and 64 characters long, are reported as `(other)`.
- As an additional safeguard, the command shortens the home directory in working paths
  and redacts credentials from log-derived working paths, model names, and tool names.
  This uses the CLI's credential redaction and values from environment variables whose
  names contain `KEY`, `TOKEN`, `SECRET`, or `PASSWORD`, ignoring case.

## Read the report

- **Totals** counts sessions once each, separating root and child sessions. Own cost sums
  recorded assistant costs and any entry-level costs on compactions or branch summaries
  (attributed to `(summary)`). Nested tool cost is shown separately and never enters own
  cost, even if there is no child session file. This keeps subagent work from counting
  twice. Money is in USD and is rounded to four decimal places for output.
- **Files** counts read pi files, unrecognized formats, unreadable files, duplicates, and
  malformed lines in the selected sessions. When a session appears more than once, the
  copy with the latest end time wins. Malformed lines and unrecognized files are not
  fatal errors.
- **By lane and by model** group own cost. The lane is derived from the working directory:
  `.worktrees/l235-example` belongs to `l235`. Outside `.worktrees`, the last directory
  name is the lane.
- **Handoffs** counts calls to `context_handoff`, a pi extension tool, alongside compactions.
  Calls per compaction is unavailable when there are no compactions.
- **Loops** lists up to 20 of the most repeated tool-and-argument pairs within sessions.
  `count` includes all occurrences in the session; `longestRun` counts only the longest
  uninterrupted run of that pair.
- **Tool errors** lists tools with errors and their error rates, highest rate first.
- **Human interventions** uses user messages after the first as a proxy for intervention.
  It counts those messages and the root sessions that had them. It excludes child-session
  messages because those prompts come from the parent agent.
- **Sessions**, when requested, shows redacted session metadata. Issue references come from
  `agent-trace:v1` markers in tool arguments. Pull request references come from GitHub pull
  request URLs in results for `gh pr create` calls; the CLI does not look them up or run
  those calls.

### Synthetic JSON example

The model name and amounts below are invented; this is not a transcript.

```json
{
  "totals": { "sessions": 1, "rootSessions": 1, "childSessions": 0, "ownCost": 0.1234, "nestedToolCost": 0.0500 },
  "files": { "read": 1, "unrecognized": 0, "unreadable": 0, "duplicates": 0, "malformedLines": 0 },
  "byLane": [{ "lane": "l235", "sessions": 1, "cost": 0.1234 }],
  "byModel": [{ "model": "example-model", "cost": 0.1234 }],
  "handoffs": { "calls": 1, "compactions": 1, "callsPerCompaction": 1 },
  "loops": [],
  "toolErrors": [],
  "humanInterventions": { "messages": 2, "sessions": 1 }
}
```

## Retention

Keep transcripts for at least 90 days if you want to compare usage over time. Compress
older logs with `gzip` to save space; the analyzer reads `.jsonl.gz` directly. The command
never compresses or deletes anything itself. Keep the raw transcripts private, even when
sharing a redacted report.

## Join sessions with GitHub

Use `cratis ai usage join` to connect local issue and pull request references to GitHub
and see how much the work and CI took. For example:

```bash
cratis ai usage join --since 2026-10-19 --csv join.csv --output json
```

The join uses your existing `gh` login. It sends only the repository and the pull request,
head SHA, or workflow run identifiers needed for GET requests. No transcript content,
prompts, tool arguments, working paths, session IDs, or costs leave the machine. Neither
PR titles nor branch names appear in the report.

Use `--offline` to skip `gh` entirely and still get local attribution and cost. If `gh` is
missing or a request fails, the command stops asking GitHub, keeps the local results, and
marks the unenriched PR rows `github-unavailable`. A missing PR is marked
`pull-request-not-found`; other PRs can still be joined. `--timeout <SECONDS>` limits each
`gh` call (default: 30 seconds).

The summary goes to stdout. JSON adds the join rows under `rows`. Unattributed sessions
are counted separately; use `--sessions` to also list their IDs and lanes. `--csv <FILE>`
writes the join rows to the named file. Create the parent directory first.

### Interpret the join

- A session uses its own issue and PR references. A session with neither inherits from its
  nearest attributed ancestor. Without an attributed ancestor, it counts as unattributed.
- Each session contributes its own cost once. Nested tool cost is not added: it can
  duplicate costs already recorded in child sessions. A session with several PRs splits
  its cost evenly among them. If the same PR is associated with multiple issues for that
  session, its share is split among those rows so `costShare` still adds up to attributed
  cost. Use `costShare`, not `cost`, when adding rows.
- CI uses the PR **head SHA**, the revision the workflows ran against. The merge SHA is
  not queried because many merge commits have no check runs. Queue time is job start
  minus job creation; run time is job completion minus job start. Both are summed over
  jobs, not measured as wall-clock time across overlapping jobs. If any job lacks the
  timestamps for a duration, that duration is unavailable, not zero.
- Cost per merged PR is the mean and median of allocated costs for the distinct merged
  PRs that were joined. PRs without CI counts successfully joined PRs with no workflow
  runs; offline and unavailable PRs are not counted as having no CI. Parked hours per
  claim: n/a (requires the local claim register).

### CSV columns

| Column | Meaning |
| --- | --- |
| `issue` | `Owner/Repo#n`, or empty if the session only has a PR. |
| `pullRequest` | `Owner/Repo#n`, or empty if no PR was recorded. |
| `joinStatus` | `joined`, `no-pull-request`, `pull-request-not-found`, `github-unavailable`, or `offline`. |
| `sessions` | Number of distinct contributing sessions. |
| `sessionIds` | Contributing session IDs, separated by `;`. |
| `lanes` | Distinct contributing lanes, separated by `;`. |
| `cost` | Full own cost (USD) of the contributing sessions, before allocation. |
| `costShare` | Allocated own cost (USD) for this row. |
| `headSha` | The PR's head commit SHA. |
| `state` | The PR's state, `open` or `closed`. |
| `merged` | Whether GitHub reports the PR as merged. |
| `createdAt` | When the PR was created, in ISO-8601 UTC. |
| `mergedAt` | When the PR was merged, in ISO-8601 UTC, or empty. |
| `ciRuns` | Number of workflow runs on the head SHA. |
| `ciConclusion` | `failure` if any run failed, `success` if all succeeded, `pending` if a run has no conclusion, or `mixed` otherwise. Empty when there are no runs. |
| `ciQueueSeconds` | Sum of job queue durations in seconds, or empty if unavailable. |
| `ciRunSeconds` | Sum of job run durations in seconds, or empty if unavailable. |

### Synthetic sample week

These identifiers, costs, and times are invented. Three issues led to four PRs. The
session for issue `#1` spent $0.80 across two PRs. The session for issue `#2` and its
child spent $0.70 in total. The lookup for the fourth PR failed, but its cost is still
attributed locally.

| Issue | PR | Join status | Cost share (USD) | Queue (s) | Run (s) |
| --- | --- | --- | --- | --- | --- |
| Example/Widgets#1 | Example/Widgets#10 | `joined` | 0.40 | 18 | 91 |
| Example/Widgets#1 | Example/Widgets#11 | `joined` | 0.40 | 22 | 80 |
| Example/Widgets#2 | Example/Widgets#12 | `joined` | 0.70 | 12 | 143 |
| Example/Widgets#3 | Example/Widgets#13 | `github-unavailable` | 0.50 | | |

One more session spent $0.25 without an issue or PR. The summary reports $2.25 total:
$2.00 attributed and $0.25 unattributed across one session.
