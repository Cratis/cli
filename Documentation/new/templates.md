---
title: Template catalogue
description: Cratis CLI templates scaffold C#, Kotlin, Java, and TypeScript projects with selectable databases, package managers, and managed template acquisition.
---

The templates come from [Cratis.Templates](https://www.nuget.org/packages/Cratis.Templates)
and the language packages listed in its catalog, installed on your machine under
`~/.cratis/templates`. You never install them by hand: the first `cratis new` downloads the
latest set from NuGet, and `cratis update` keeps it current (see
[Where templates come from](#where-templates-come-from)). `--version` uses another version for
a single run:

```bash
cratis new cratis --language csharp --version <version>
```

`cratis new list` shows four project concepts. The `cratis` web application has
C#, Kotlin, Java, and TypeScript variants; the other three projects are C# only. Inspect a
project's parameters with `cratis new <template> --language <name> --parameters`.

## Languages

Instantiating requires `--language`. The language selects the template package
and the project variant, defaulting to `cratis` when no project is named:

| Language | Default project | Package |
| --- | --- | --- |
| `csharp` (C#; `c#` accepted) | `cratis` | `Cratis.Templates` |
| `kotlin` | `cratis` | `Cratis.Templates.Kotlin` |
| `java` | `cratis` | `Cratis.Templates.Java` |
| `typescript` | `cratis` | `Cratis.Templates.TypeScript` |

The packages listed in the catalog release in lockstep, so one installed version covers all of
them; `--version` overrides it for a single run. TypeScript requires a `Cratis.Templates` release
that lists `Cratis.Templates.TypeScript` in its catalog. Run `cratis update` if your installed
set does not include it.

```bash
cratis new --language csharp -n MyApp
cratis new --language kotlin -n MyKotlinApp
cratis new --language java -n MyJavaApp
cratis new --language typescript -n MyTypeScriptApp
```

Languages and templates are matched case-insensitively. For another project, use its short
name, for example `cratis new cratis-aspire --language csharp`. If the default is missing
from a selected package, the error lists templates available for that language.

## Package acquisition

Package IDs and complete version tokens are validated before acquisition. Exact versions keep their spelling, including supported legacy numeric versions, prereleases and build metadata. New feed and local `.nupkg` installs are extracted and structurally checked in a contained staging directory before promotion. A failed replacement keeps the previous install; existing complete caches remain usable offline without redownload. Completion metadata records installation, not package authenticity. Explicitly selected local folders remain trusted inputs.

## How templates are organized

Templates are **concepts**: the `cratis` concept is one template with C#, Kotlin, Java, and TypeScript
derivatives, formalized by the packages themselves — the derivatives share a `groupIdentity`,
each declares its language in `tags.language`, and the C# member carries the higher precedence
so it is the concept's default. The listing and the wizard collapse them into one entry; the
language question (or `--language`) selects the derivative. Every concept also declares its
databases through the `Database` parameter's choices.

## cratis — Cratis Web Application

The full-stack starting point: a Cratis web application with an Arc backend, a React frontend
built with Vite, and the Cratis AI configuration wired in. Available in C#, Kotlin, Java, and
TypeScript. The TypeScript variant uses MongoDB and requires Node.js `^22.19.0` or `>=24`.

```bash
cratis new cratis --language csharp -n MyApp -o MyApp
```

| Parameter | Type | Choices | Default | Description |
| --- | --- | --- | --- | --- |
| `--Framework` | choice | `net10.0` | `net10.0` | Target framework |
| `--packageManager` | choice | `yarn`, `pnpm`, `npm`, `none` | `yarn` | Package manager for frontend dependencies |

The template adds the `Cratis` and `Cratis.Arc.MongoDB` package references with versions
resolved at scaffold time, restores packages when dotnet is available, installs frontend
dependencies through your chosen package manager (a script post action — see the
[--allow-scripts contract](index.md#scripts-and-the---allow-scripts-contract)), and prints
getting-started instructions. Choose `none` to skip frontend tooling entirely.

```bash
cratis new cratis --language csharp -n MyApp --Framework net10.0 --packageManager none --allow-scripts no
```

## cratis-aspire — Cratis Aspire Application

The web application with [.NET Aspire](https://learn.microsoft.com/dotnet/aspire/) orchestration:
a solution with composition and infrastructure projects, the Aspire dashboard, and the full
observability stack.

```bash
cratis new cratis-aspire --language csharp -n MyApp -o MyApp
```

| Parameter | Type | Choices | Default | Description |
| --- | --- | --- | --- | --- |
| `--Framework` | choice | `net10.0` | `net10.0` | Target framework |

The scaffold is a multi-project solution; each project's package references are resolved to
concrete versions, so the output is buildable the moment restore runs.

## cratis-chronicle-console — Cratis Chronicle Console

The smallest starting point: a console application connected to a Chronicle event store, with a
docker-compose file for the server.

```bash
cratis new cratis-chronicle-console --language csharp -n MyApp -o MyApp
```

| Parameter | Type | Choices | Default | Description |
| --- | --- | --- | --- | --- |
| `--Framework` | choice | `net10.0` | `net10.0` | Target framework |

## cratis-chronicle-web — Cratis Chronicle Web

A minimal web application connected to a Chronicle event store — the console template's web
sibling.

```bash
cratis new cratis-chronicle-web --language csharp -n MyApp -o MyApp
```

| Parameter | Type | Choices | Default | Description |
| --- | --- | --- | --- | --- |
| `--Framework` | choice | `net10.0` | `net10.0` | Target framework |

## Database selection

`--database` selects the database backend the scaffolded application uses:

```bash
cratis new cratis --language csharp -n MyApp --database postgresql
```

The value is matched case-insensitively against the supported backends — `mongodb`, `postgresql`,
`mssql` and `sqlite` — and defaults to `mongodb`. It is applied as the template's `Database`
parameter, so a template authors its database support the way it authors any parameter:
choices on the parameter constrain the offered backends, conditions switch on it
(`#if (Database == PostgreSQL)` with quoteless literals enabled), and switch or derived symbols
derive values from it. When the parameter declares choices, the selection is injected in the
choice's canonical casing.

The templates in the catalogue today target MongoDB. A template that declares no `Database`
parameter ignores the default and rejects an explicit `--database` with an error naming the
template, so an unsupported selection is never silently dropped.

## Where templates come from

The template set is installed under `~/.cratis/templates`:

```text
~/.cratis/templates/
├── installed.json                    # the version cratis new uses, and its packages
└── packages/
    ├── Cratis.Templates/1.8.0/
    ├── Cratis.Templates.Kotlin/1.8.0/
    └── Cratis.Templates.Java/1.8.0/
```

- **First use.** When nothing is installed, `cratis new` downloads the latest stable set from
  the NuGet feeds your `NuGet.Config` lists (nuget.org by default) and records it in
  `installed.json`. It prints one line saying so.
- **Afterwards.** `cratis new` uses the installed set and does not touch the network, so it
  works offline.
- **Updating.** `cratis update` updates the CLI, then checks for a newer set and installs it.
  Skip that step with `cratis update --no-templates`. A set is recorded as installed only after
  every one of its packages has downloaded completely, so an interrupted or failed download
  leaves the set you had in place; the update reports why the templates were not updated.
- **Offline first use.** If the first download fails, `cratis new` falls back to the newest
  complete set already in `~/.cratis/templates/packages` (an earlier CLI version may have
  downloaded one) and says so. With nothing there, it stops with exit code `2` and tells you to
  try again once NuGet is reachable, or to pass `--template-path` with a local package.

The set's packages and the oldest CLI that can use it are listed in the catalog the
`Cratis.Templates` package carries (`catalog.json`, maintained in the
[Cratis/Templates](https://github.com/Cratis/Templates) repository). When a newer set needs a
newer CLI, `cratis update` keeps the installed set and tells you which CLI version it needs. A
package without a catalog uses the three legacy packages: `Cratis.Templates`,
`Cratis.Templates.Kotlin`, and `Cratis.Templates.Java`.

To start over, delete `~/.cratis/templates` — the next `cratis new` downloads the latest set again.

## Templates from other packages

The catalogue is the curated default, not a boundary. Any package that follows the same layout —
a `.template.config/template.json` at any depth — can be instantiated:

```bash
cratis new <short-name> --language <name> --package <package-id> --version <version>
cratis new <short-name> --language <name> --template-path <folder-or-nupkg>
```

A template's `tags.language` must match `--language`; untagged templates count as C#.
Local folder feeds in your `NuGet.Config` are honored the same as nuget.org, which makes
inner-loop iteration on templates straightforward: pack locally, point a feed at the output,
scaffold, repeat.

Repository-level `NuGet.Config` can add or override feeds. If the CLI finds one (of any
casing) from the working directory up to the filesystem root, including along the
symlink-resolved path, it uses **all** template feeds without credentials. It also uses
feeds anonymously if it cannot verify the config files or their search paths. The CLI
warns once per run when it ignores a `packageSourceCredentials` section in any config,
including a repository or ancestor config. It does not read credentials from repository configs.

For an authenticated template feed in CI, remove the repository NuGet config and define
both the HTTPS source and its `packageSourceCredentials` entry with a `%TOKEN%` password
in the same user config, outside the checkout: `%APPDATA%\NuGet\NuGet.Config` on Windows, or
`~/.nuget/NuGet/NuGet.Config` on Linux and macOS. On Windows the CLI also still reads
`%USERPROFILE%\.nuget\NuGet\NuGet.Config` at lower precedence. Set `TOKEN`
from your CI secret store. The user or machine config must not be inside the invocation
directory or source tree, even through a symlink. The CLI looks for `.git`, `.hg`, `.jj`,
or `.svn` in ancestor directories to identify the source tree.

Authenticated feeds must use HTTPS. The CLI sends credentials only to the configured source's
scheme, host, and port, and does not follow redirects on authenticated requests. Package resources on a different origin are requested without the
source's credentials. Source URLs must not contain user information. If a feed is refused for
one of these authentication rules, the CLI does not try a later feed.
