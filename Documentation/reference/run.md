---
title: Run Screenplay models with Cratis CLI
description: Boot a local Stage sandbox from a Screenplay file or folder, with a Chronicle kernel and in-memory event store, using cratis run.
---

`cratis run` boots a local [Stage](https://github.com/Cratis/Stage) sandbox from a Screenplay (`.play`) file or a folder of them. It packages a Chronicle kernel, the Stage engine, and an in-memory event store into a single throwaway container so you can play with an event model straight from its `.play` source — no server to set up, nothing to clean up afterward.

```bash
cratis run [PATH]
```

```text
  Running the Screenplay from /work/invoicing

  Stage API           http://localhost:9090
  API reference       http://localhost:9090/scalar/v1
  Chronicle Workbench https://localhost:35000
                      HTTPS only — sign in with admin / ChangeMeNow!

  ✓ Ready — event model 'Invoicing' as event store 'gentle-zephyr'
  Runtime engine      semantic
  Press Ctrl+C to stop
```

You point it at a folder of `.play` files (or run it from inside one), or at a single `.play` file, and it hands exactly that to the Stage container, read-only. The Stage compiles the file, or every `.play` file in the folder as one application, and exposes a live API you can drive — plus the Chronicle Workbench, for looking at what the model does to the event store.

```bash
cratis run ./screenplays
cratis run "./screenplays/invoicing model.play"
```

The container's own output is kept out of the way. While it boots you get a
progress line — pulling the image, starting Chronicle, compiling the Screenplay
files, registering read models — and `Ready` appears once the Stage reports
that the model is ready to run. A model the selected engine cannot execute
is reported as a refusal instead of a ready session.

## Prerequisites

- **Docker** must be installed and the `docker` command on your `PATH`. `cratis run` shells out to `docker run`.
- The `cratis/stage` image is pulled automatically on first use.

## Arguments

| Argument | Description |
|---|---|
| `PATH` | Screenplay (`.play`) file, or folder of Screenplay files, to run. A folder is searched recursively. The `.play` extension matches in any casing. Defaults to the current directory. |

## Options

| Option | Description |
|---|---|
| `--tag <TAG>` | The `cratis/stage` image tag to run. Default: `6.79.0`, the Stage version this CLI renders with. |
| `--stage-setting <KEY=VALUE>` | Set Stage configuration; repeat for multiple settings. Keys are colon-separated and relative to `Stage`, for example `Sandbox:Users=true`. Passed as container environment variables, not shell text. Not for secrets. |
| `--engine <ENGINE>` | Runtime engine: `semantic` (default) or `eventmodel` (deprecated explicit fallback), case-insensitive. A refusal never switches engines. See [Runtime engines](#runtime-engines). |
| `--sample-data [PACK]` | Seed user-authored sample data into the disposable semantic sandbox. Off by default. Without `PACK`, use the first UI profile's bindings, then active pack. An explicit pack name or id overrides both. |
| `--port <PORT>` | Host port to publish the Stage API on. Default: `9090`. |
| `--workbench-port <PORT>` | Host port to publish the Chronicle Workbench on. Default: `35000`. |
| `--allow-remote` | Publish a standalone sandbox's Stage API and Workbench on all IPv4 host interfaces (`0.0.0.0`) instead of loopback (`127.0.0.1`). Off by default. Does not add authentication or change authenticated-stack bindings. |
| `--package-set <FILE>` | Approved package set (JSON) naming the custom runtime packages the `ui profile` may use, beyond `core`, `scene.web`, `Cratis.Components`, `PrimeReact` and `Cratis.Blueprint.Default`. The Stage loads them at runtime. See [Custom packages](#custom-packages). |
| `--packages <FOLDER>` | Folder holding a folder for each approved package, named by its npm name (for example `./node_modules`). Default: the folder the package set is in. Needs `--package-set`. |
| `-e`, `--environment <NAME>` | The [environment](../environments/index.md) to run with. Default: the selected one, then `development`. Only read when the model declares `authentication`. See [Authentication and onboarding](#authentication-and-onboarding). |
| `--auth-port <PORT>` | Host port to publish AuthProxy on when the model declares `authentication`. This is the address to open. Default: `8080`. |
| `--lobby-port <PORT>` | Host port the onboarding lobby is reached on when the model declares `onboarding`. Default: `8081`. |
| `--authproxy-tag <TAG>` | The `cratis/authproxy` image tag. Default: `latest`. |
| `--ante-tag <TAG>` | The `ghcr.io/cratis/ante` image tag. Default: `3.2.1`. |
| `--detach` | Wait until the Stage is ready, print its addresses and the container name, then exit with the sandbox left running. Stop it with [`cratis stop`](stop.md). Refused (exit code `5`) for models with `authentication`, `onboarding`, extensions or `--sample-data`, because the files and containers those need are removed when the command ends. See [Running in the background](#running-in-the-background). |
| `--timeout <SECONDS>` | Seconds to wait for the Stage to become ready before it is stopped and the command exits with a server error. Default: `300` with `--detach`; a foreground run waits indefinitely unless you pass it. With `--detach`, pulling the image is not counted. |
| `--verbose` | Stream the container's output instead of showing startup progress, and list every runtime refusal after its grouped summary. With authentication, every container's output is streamed, each line led by the container's role. JSON formats keep container output captured. |
| `--min-severity <SEVERITY>` | Filter Screenplay diagnostics as in [`screenplay validate`](screenplay.md#compiler-diagnostics). This does not filter Stage container output or change what blocks startup. |

`cratis run` runs ESM v27 composite read-model keys and ESM v28 Uuid equality and inequality on the `semantic` engine (the default). The deprecated `eventmodel` engine refuses both; Uuid comparisons report `STAGE-ESM-049`.

Global options such as `-o/--output` are also accepted — see [Global Options](global-options.md).

## What it does

File and folder runs bind the standalone Stage API and Workbench to `127.0.0.1` by default. To share a local sandbox deliberately, use `cratis run ./screenplays --allow-remote`; both mappings then use `0.0.0.0`. This is an explicit local sandbox choice, not added authentication. Restrict access with your host's network controls. When the model declares authentication, the stack's explicit backend bindings remain authoritative: the flag does not expose Stage or its private auxiliary services and does not change AuthProxy's ports.

For a folder, the command mounts it read-only into the Stage container and publishes both of the container's ports on host loopback (replace `<STAGE_TAG>` with the Stage version bundled with your CLI):

```bash
docker run --rm --name cratis-stage-a1b2c3d4 -p 127.0.0.1:9090:9090 -p 127.0.0.1:35000:35000 -v "$PWD":/eventmodel:ro -e Stage__Runtime__Engine=semantic cratis/stage:<STAGE_TAG>
```

For a single file, it mounts only that file, read-only, at a fixed path and passes that path to the Stage after the image:

```bash
docker run --rm --name cratis-stage-a1b2c3d4 -p 127.0.0.1:9090:9090 -p 127.0.0.1:35000:35000 -v "$PWD/invoicing.play":/eventmodel/input.play:ro -e Stage__Runtime__Engine=semantic cratis/stage:<STAGE_TAG> /eventmodel/input.play
```

- A folder is mounted at `/eventmodel` inside the container; Stage finds every `.play` file beneath it and compiles them as one application.
- A file is mounted at `/eventmodel/input.play`, and Stage compiles just that file. The folder it sits in is never mounted, so its sibling files stay out of the container. Use a dedicated folder for models with file attachments, because single-file `cratis run` mounts only the `.play` file.
- The file or folder is passed to Docker as a single argument, without a shell, so spaces and commas in the path are fine. A colon is not — Docker's `-v` option uses it as a separator — so a path containing one is rejected before Docker is started. A Windows drive letter is fine.
- The image tag is the Stage version this CLI renders with unless `--tag` asks for another. The Stage image compiles with its bundled Screenplay version, which can differ from the CLI renderer's Screenplay version. Running a single file needs a `cratis/stage` image of 3.16.0 or later.
- The Stage API is published on `http://localhost:9090` (change the host side with `--port`). Its API reference is at `http://localhost:9090/scalar/v1`.
- The **Chronicle Workbench** is published on `https://localhost:35000` (change the host side with `--workbench-port`), so you can inspect the session's events, observers and read models while it runs.
- The container is named `cratis-stage-<random>`, so a running sandbox is recognizable in `docker ps` and several can run side by side on different ports.
- `--rm` removes the container when it exits, so every run starts from a clean, in-memory store.

The Workbench is **HTTPS only** — open `https://localhost:35000`, not `http://`. The Chronicle port multiplexes
HTTP/1.1 and HTTP/2 through ALPN, which requires TLS, so a plain `http://` request to it returns nothing at all
(`ERR_EMPTY_RESPONSE` in a browser, `curl: (52) Empty reply from server`). The certificate is a self-signed
development one, so your browser warns the first time. Sign in with the Stage image's development credentials —
user `admin`, password `ChangeMeNow!`.

## Runtime engines

`semantic` is the default for `cratis run`, for both file and folder inputs. It evaluates validation, requirements, authorization, conditional production and constraints before accepting commands, and supports command routes. It refuses unsupported model capabilities rather than executing a partial model.

The Stage Host and Docker image also default to `semantic`. To keep the previous engine behavior, select the deprecated `eventmodel` fallback with `--engine eventmodel`. It logs a warning at startup and will be removed in Stage v6. It does not enforce validation, requirements, authorization, conditional production or constraints, and refuses routed models with `STAGE-ESM-030`.

```bash
cratis run ./screenplays
cratis run ./screenplays/invoicing.play --engine eventmodel
```

The CLI always passes `Stage__Runtime__Engine` to the container, independent of the image's default. A `--tag` older than the bundled Stage may not support this setting; when Stage reports its engine, the startup output shows what actually runs, not just what you requested.

A ready semantic sandbox can still refuse to compile an inline validation or reducer. `cratis run` reports these as grouped warnings (also in ready JSON), without stopping the sandbox. When Stage supplies a source location, the file and line point into your original `.play` file or folder, even with sample data mounted. Only structured coordinates are mapped: generated seed paths and missing or out-of-model files stay model-relative. Older reports without coordinates show the refusal code but no authored location. Warning text omits raw sandbox messages and artifact IDs. Images without an admission report add no warnings.

A refusal stops the container and exits with `5`. The CLI does not restart or switch engines. If you explicitly selected `--engine eventmodel` and an issue points to semantic, the refusal suggestion includes the exact retry command, preserving your path and non-default options, for example:

```bash
cratis run "./my models" --engine semantic --port 9191
```

Stage sends commands through Arc command proxies, preserving API base paths, microservice and identity headers; `/stage/routes` includes command JSON schemas keyed by full command name.

The semantic sandbox is still disposable: restarting the container loses its in-memory state, and an exit-42 warm handoff resets its in-memory kernel. Semantic read models live in Stage's in-process world, not in Chronicle projections; the Workbench still shows the event log. See Stage's [semantic execution configuration and limitations](https://github.com/Cratis/Stage/blob/main/Documentation/docker/index.md#opt-in-to-semantic-execution).

## Application shell

A `layout` can declare the shell's `outlet topbar of navigation` and `outlet sidebar of navigation`, a `module` can write `outlet <name> inherits`, `extends` or `overrides` for them, a screen `toolbar` can carry `button`s that name a State Change `slice`, and a profile can select `sample data`. The live Stage draws them with the same Scene components the Studio preview and a rendered application do: `cratis run` renders them as authored.

```bash
cratis run ./Integration/Cli/Shell/model
```

The CLI compiles with Screenplay 6. A model written with the earlier `navigation topbar|sidebar` regions or component `outlet` forms is refused with a message naming the migration; run `screenplay migrate <model root> --from 5 --to 6` once to rewrite it.

- The topbar shows the application's items and logo. Going to another module swaps the sidebar for the module's effective navigation: the application's items when the module declares nothing, only its own when it `overrides`, the application's then its own when it `extends`. The module and the feature that hold the page are marked active, and an item that targets a module opens the module's first feature.
- A toolbar `button` that names a State Change slice opens the slice as a task dialog built from the command's schema (title, `State Change · <Slice>`, one labelled field per command property, `Cancel` and the button title). Submitting posts the command to the route the Stage registered; cancelling posts nothing.
- The address is the state: `#/OrderScreen` reloads or shares to the same module, sidebar and page, and the browser's back button returns to the previous feature.
- **The root template, its options and the appearance decide the shell.** A profile's `root template` (an own layout or template, or `root template blueprint Cratis.Blueprint.Default AppShell version "^1.0"`) is the shell the live Stage starts in, chosen by Scene's `resolveEffectiveShell` exactly as the Studio preview chooses it; `option showFooter false` leaves the footer out, `option navigationMode slim` starts the sidebar slim, and `appearance` (`color scheme light|dark|system`, `accent "#e11d48"`) sets the colour scheme and the theme's primary colour. A root template that cannot start is reported before Docker starts - the compiler's `PLAY0790`-`PLAY0799`, or `CLI-RENDER-019` for a version pin no installed blueprint satisfies - and the Stage never draws a different shell instead.
- **Sample data is opt-in for the sandbox.** A `sample data` pack does not populate runtime queries by default. `--sample-data` can derive seed events for the disposable sandbox; the runtime Scene document still carries no pack or selection. Production artifacts from `cratis render` remain sample-data-free (spec SD6).
- Before Docker starts, the compiler's errors about the shell are reported with their code and `file(line,column)` location, exactly as `cratis render` and `cratis screenplay validate` report them, and nothing is started (exit code 5): a navigation item whose target does not exist or is outside its module (`PLAY0748`, `PLAY0750`), a slot no layout declares (`PLAY0749`), a duplicate item id (`PLAY0747`), a toolbar button that names a slice that is not a State Change slice or does not exist (`PLAY0762`), and a sample data selection no pack satisfies (`PLAY0714`). See Screenplay's [navigation](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/navigation.md) and [sample data](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/sample-data.md) references for the full set.

The CLI's own CI (`scripts/test-shell-application.sh`) runs one fixture application with three modules (one inheriting, one overriding, one extending the sidebar) through `cratis run` on a live Stage (once with an own root template and once with the default blueprint's) and through `cratis render`, a build and a launch on the generated backend, and drives all of them with the same browser scenario, which also checks the shell options and the appearance; it then checks that `cratis run` and `cratis render` both refuse a root template whose version pin no installed blueprint satisfies.

## Stage settings and modeled users

Stage settings are explicit; declaring `user` entries alone does not enable the sandbox user picker.
With Stage 5.1.2 or newer and a model with users, run:

```shell
cratis run ./screenplays \
  --stage-setting Sandbox:Users=true \
  --stage-setting Sandbox:UsersAllowRemote=true
```

The second setting is needed because traffic from the host reaches Stage from outside the container's
loopback interface. Host ports still bind to `127.0.0.1` unless you pass `--allow-remote`.
Modeled users are development identities, not authentication. Do not expose this sandbox to untrusted callers.
Do not enable modeled users for a model running behind AuthProxy: Stage rejects users together with forwarded identity.

Each option becomes a separate `-e Stage__KEY=VALUE` argument to Docker: `Sandbox:Users=true` maps to
`Stage__Sandbox__Users=true`. Keys must start with an ASCII letter and contain only letters, digits and
colons separating nonempty sections; numeric sections support indexed settings. Values may contain spaces
and equals signs, but not newlines or null characters. An empty value is allowed. Repeated keys use the last
value, and explicit settings override configuration supplied by the run command. Invalid settings are rejected
before Docker starts. Settings are visible in process arguments and container configuration; use the environment
and extension secret mechanisms for secrets instead.

## Sample data in the sandbox

Opt in to populate runtime queries from a model's user-authored sample data pack:

```shell
cratis run ./screenplays --sample-data
cratis run ./screenplays --sample-data NordicDemo
cratis run ./screenplays/invoicing.play --sample-data NordicDemo
```

Without a pack argument, the first UI profile's per-read-model bindings take precedence over its active pack. An explicit pack name or id overrides both; the profile's shape-to-read-model mappings still apply. An unknown explicit pack is refused before Docker starts. Blueprint-only packs produce a warning: their rows are not available to this path yet. `--sample-data --engine eventmodel` is refused; use the default semantic engine.

The CLI derives normal Screenplay seed events from scalar projection mappings: direct event properties, `$eventSourceId` and literals. It preserves creation and later update events in projection order, so separate price or approval events can populate the same row. When no event-source-id mapping exists, it derives a stable sandbox id from the pack, read model and row position. An authored `seed` for that id wins; the generated row is skipped with a warning.

Collections remain empty. The CLI reports `<ReadModel>.<property> stays empty: sample data cannot give rows to a collection property yet (Cratis/Screenplay#1000)`. It seeds the scalar fields it can derive, warns about joins, custom keys and non-invertible expressions, and skips rows whose required event properties cannot be supplied safely. This does not implement collection sample-data authoring.

The flag mounts your original input read-only at `/eventmodel/model` (or `/eventmodel/model/input.play` for a single file), with a temporary seed file mounted read-only beside it at `/eventmodel/cratis-sample-data.play`. Stage compiles their common `/eventmodel` folder. A single-file input does not bring unrelated sibling files into the sandbox. Your source files are neither rewritten nor reprinted. Restart the command after model changes to regenerate the seeds; the temporary seed file is removed on exit, failure or cancellation. The events live only in the disposable sandbox.

This does **not** change `cratis render` or a generated production application. Sample data is still excluded from production artifacts and never seeds production data.

## Authentication and onboarding

A model without an `authentication` block runs exactly as described above. A model with one is meant to be reached by signed-in people, so `cratis run` starts the application the way it runs in production: behind [AuthProxy](https://github.com/Cratis/AuthProxy), with the values of an environment.

```bash
cratis run ./screenplays            # the development environment
cratis run ./screenplays -e staging
```

```text
  Application         http://localhost:8080
  Stage API           http://localhost:9090
  ...
  ✓ Ready
  Application (AuthProxy) http://localhost:8080
  Onboarding lobby        http://localhost:8081
  Onboarding emails       /work/.cratis/local/mail
                          Written as .eml files, never sent — the environment names no mail server
```

**The environment is resolved before Docker starts.** The model says which identity providers it signs in with; the environment holds each provider's client id, client secret and authority (see [environments](../environments/index.md) and [secrets](../environments/secrets.md)). When a key is missing, nothing is started: the command lists the keys it lacks - never their values - and exits with `5`:

```text
Environment 'development' is missing 2 key(s) the model needs: authentication.providers.GitHub.clientId, authentication.providers.GitHub.clientSecret
```

A secret that needs the passphrase is unlocked as for `cratis config`: `CRATIS_PASSPHRASE`, `CRATIS_PASSPHRASE_FILE`, or a prompt. `cratis config --missing <path>` lists the same keys for a model without running it.

**What is started.** Every container of a run joins a Docker network created for it, named `cratis-run-<id>`:

| Container | When | What it does |
|---|---|---|
| `cratis-stage-<id>` | always | The Stage, as before. Its ports are published on `127.0.0.1` only, since the Stage on its own trusts every caller. It is given `CRATIS_ENVIRONMENT`, `CRATIS_SECRETS_DIRECTORY` and `CRATIS_CHRONICLE_CONNECTION_STRING_FILE`, and the event store is named `Application`. Behind AuthProxy it also gets `Stage__Sandbox__ForwardedIdentity=true`, so the sandbox trusts the identity AuthProxy forwards instead of playing a persona. |
| `cratis-authproxy-<id>` | model has `authentication` | `cratis/authproxy`, configured from the model's providers and the environment through AuthProxy's [application contract](https://github.com/Cratis/AuthProxy/blob/main/Documentation/configuration/application-contract.md), with `Development` on. Published on `127.0.0.1:<--auth-port>`; it routes to the Stage. This is the application's address. |
| `cratis-mongo-<id>` | model has `onboarding` | `mongo:8`, the database Ante keeps invitation state in. |
| `cratis-ante-<id>` | model has `onboarding` | `ghcr.io/cratis/ante:3.2.1`, the application's own Ante, in development mode, connected to the Stage's Chronicle and wired to AuthProxy. It shares AuthProxy's network stack, so AuthProxy reaches it on loopback - the only form of plain HTTP its contract accepts - and nothing else can. The lobby is reached through AuthProxy on `127.0.0.1:<--lobby-port>`, on the same host name as the application so one sign-in serves both. |

Register `http://localhost:<--auth-port>/signin-<identity in lowercase>` with each identity provider as its callback, for example `http://localhost:8080/signin-github`.

With `onboarding`, Stage addresses invitations to `application.lobby`, the audience Ante listens on. Ante sends replies to `application.operator` when the request does not name a reply audience. Both names come from the sandbox's `Application` event store.

Ante is configured from the model: the signup outcome, the invitation types, the personas an invitation may grant, and the legal terms files, which are resolved relative to the model's folder and mounted read-only. A legal file that does not exist stops the run before Docker starts. Invitation signing keys are generated by Ante into a folder that lives only for the run. AuthProxy signs its assertions with a key pair generated for the run, so nothing signed by one run is trusted by another.

**An invitation is accepted only with a sign-in that sends a verified email.** Ante requires evidence of the invited email address (`Ante__Invitations__Exchange__RequireRecipientEmailEvidence`), so AuthProxy binds each invitation to its recipient (`Cratis__AuthProxy__Invite__RequireVerifiedEmail`): the provider must report exactly one verified email, equal to the invited address. An OpenID Connect provider reports it through `email_verified`; for GitHub, AuthProxy asks GitHub's email endpoint for the account's verified primary address. An invitee whose provider reports no verified email, or a different one, is refused.

**Onboarding emails never reach real recipients unless the environment says so.** The `onboarding.email.*` keys are only required when the environment configures a mail server (`onboarding.email.server.host`). Without one, the Stage is given `CRATIS_MAIL_PICKUP_FOLDER`, and the emails the application sends are written as `.eml` files to `.cratis/local/mail` in the project (kept out of version control with the rest of `.cratis/local`), whose path the command prints. With a mail server in the environment, the mail settings are handed to the Stage as secrets and the emails are sent.

**Secrets are never in a command line or in output.** The environment's values reach the containers as files - one file per key, named by the key - in a temporary folder only your user can open, mounted read-only, and deleted when the command ends. On Linux the containers that read them run as your user so they can; the folder and files are mode `0700` and `0600`. The container arguments, the progress output and the JSON output carry only names, paths and values that are not secret.

`Ctrl+C` stops every container in reverse order, removes the network and deletes the temporary folder before the command exits. If the Stage or any other container stops by itself, the rest are stopped and the command exits with a server error, showing the last lines the container wrote.

The `--output json` document gains `application` (AuthProxy's address), `services` (each service's `name` and `url`) and `mailFolder` (null when emails are sent).

## Extensions

A model whose systems are realized by [extensions](extension.md) runs with their packages, settings and secrets. Naming a package in a model is never a trust decision, so `cratis run` admits the extensions before it starts Docker, and nothing starts when one is refused.

1. **The lock.** Every `extension` line must be pinned in `screenplay.lock` for the version the model writes. `cratis run` never resolves a range itself; run [`cratis extension restore`](extension-restore.md) and commit the lock. Without a lock entry the run exits with `5`.
2. **The allow-list.** The publisher the lock records must be on the allow-list in `.cratis/extensions.json`, and the reference the lock resolved to must be one it may supply. Otherwise the run exits with `5` and names the extension, the publisher and what to change. See [the allow-list](extension.md#trust).
3. **The cache.** The contracts the compiler reads are restored from the lock into the digest-keyed cache, without any network when they are already there. A package whose digest, contract hash or signature no longer matches the lock fails with the exit code `cratis extension restore` uses.
4. **Settings and secrets.** The values come from the [selected environment](../environments/index.md#extension-settings-and-secrets): `systems.<System>.<setting>` for the settings an extension declares, `secrets.<Name>` for named secrets, and the registry credentials. A value the environment lacks exits with `5` and lists the keys, never their values. List them first with `cratis config --requires <model>`.
5. **The Stage.** Stage receives the values as `systems__<System>__<setting>` configuration, which is where it reads settings and secrets from, turns the extension protocol on, and fetches each package itself from the lock, verifying the digest, the signature and the allow-list again. It keeps downloaded packages by digest in a folder on your machine (the `packages` folder beside the extension cache), so a package is pulled once across runs, and starts each backend in its tier when it is first needed and stops it after its idle timeout. [Activation, tiers and what Stage requires](https://github.com/Cratis/Stage/blob/main/Documentation/extensions/execution-tiers.md) are described by Stage, and [packages and trust](https://github.com/Cratis/Stage/blob/main/Documentation/extensions/packages.md) too.

**Secrets never appear on a command line, in output or in a file that is committed.** Public settings are passed with `-e`. Secret values and registry credentials are written to a file in the run's temporary directory that only your user can read, passed to Docker with `--env-file` and deleted when the run ends. A secret value that spans several lines, or credentials for a registry host with a port, cannot be passed that way; the run refuses, naming the setting. The allow-list is rewritten into the shape Stage reads, together with the signing keys of the publishers of the locked packages, and mounted read-only; your `.cratis/extensions.json` is not changed.

The model has to be run as a folder: a single `.play` file cannot carry the lock the Stage reads packages from, and the run exits with `5` and asks for the folder.

```bash
cratis config --requires ./model         # what is missing?
cratis config set secrets.StripeKey      # set it (read from stdin or a prompt)
cratis run ./model -e development
```

Related reading in the other products: [extension contracts and the lock](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/extension-contracts.md), [system settings and named secrets](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/environments.md#system-settings-and-named-secrets) and [how Stage hands settings and secrets to an extension](https://github.com/Cratis/Stage/blob/main/Documentation/extensions/host-services.md#settings-and-secrets).

## Custom packages

A `ui profile` uses React Aria through `Cratis.Components` by default, and listing `PrimeReact` in its `packages` opts in to PrimeReact. It can name packages beyond the five the Stage ships (`core`, `scene.web`, `Cratis.Components`, `PrimeReact` and `Cratis.Blueprint.Default`) once the application approves them in an [approved package set](screenplay.md#custom-runtime-packages) - the same document `cratis render --package-set` takes. `cratis run` hands it to the Stage, which loads the packages at runtime instead of compiling them in:

```bash
cratis run ./screenplays --package-set ./approved-packages.json --packages ./node_modules
```

- For a published Scene blueprint such as `Cratis.Blueprint.Invoicing`, [Use a published Scene blueprint](screenplay.md#use-a-published-scene-blueprint) shows how to build the approved package set.
- Before Docker starts, the `ui profile` is resolved against the shipped and the approved packages. A package that is neither is refused with `CLI-RENDER-007` (exit code 5) and nothing is started, so a typo or a forgotten approval never produces a sandbox that shows a placeholder where the package's component belongs.
- The set is mounted read-only at `/packages/approved-packages.json` and the folder of each approved package, `<packages folder>/<npm name>` (for example `./node_modules/@acme/scene.charts`), read-only at `/packages/<npm name>`. Only those folders are mounted, never the folder that holds them. A package whose folder is missing is refused before Docker starts.
- Each package folder holds the **browser build** of the package: an ES module (named by its `package.json` `exports`, `module` or `main`, else `index.js`) that exports the bundle the set's `module.export` names and leaves `react`, `react/jsx-runtime`, `react-dom` and `react-dom/client` external - the Stage resolves them to its own React so the package's hooks and contexts are the Stage's - plus the style sheets the set lists. Anything else the module imports must be bundled into it.
- The Stage serves only those folders, loads each module from the URL it reports itself, and checks the loaded bundle against the declaration in the set. A package that is missing, does not load, lacks its export or differs from its declaration stops the Stage with the reasons on the page; it never renders the profile with the package silently absent.
- Running an older Stage image (`--tag`) that predates package loading ignores the mounts and renders only the shipped packages. Stage 4.80.0 or later loads custom packages (the default tag of this CLI).

## Output

The container's output is hidden while it starts, and replaced by a progress
line. After the Stage API answers, the command polls `/stage/status` until
Stage reports `ready` or `unsupported`. The `warm` and `loading` states keep
waiting; merely listening on HTTP does not mean the model can run. A semantic
`ready` response confirms that registration and admission have completed.
For EventModel, or a response without an engine field, the command also waits
for read-model registration output or the existing 15-second grace period,
because EventModel can report `ready` while registration is still running.

When a ready session has ignored notes, table output adds one muted line, for
example `2 notes the engine ignored (use --verbose to list them)`. With
`--verbose`, or in plain output, the notes are listed under **Ignored by this
engine** with the same grouping as a refusal. Quiet output shows nothing.

A refusal stops the container started by the command and exits with validation
error code `5`, without restarting on another engine.
Table and plain output group similar issues by kind, replacing quoted names with
placeholders. The summary lists these categories in order:

- **Fix your model** — missing required example properties and timeline ordering problems.
- **Not supported by this engine yet** — other engine or language capability gaps.
- **Ignored by this engine** — authoring, realization or operational metadata, and explicitly deferred surfaces reported by Stage.

Each category shows its total issue count. Each kind shows its count and up to
three source locations (or artifact names), followed by the number of remaining
locations. All reported categories still block admission; the metadata label does
not turn a refusal into success. `--verbose` adds every original issue's
capability, artifact and details after the grouped summary.

A reducer body or a code-bodied validation rule does not refuse the whole session on the semantic
engine (Stage 4.145.0 and later): the Host refuses only the commands and queries that reach such a body,
with `STAGE-IMPL-003` naming it, and the rest of the model runs.

Newer Stage images (4.113.0 and later) also report `notes` from `/stage/status`:
compiler information and warning diagnostics that the engine ignored. Notes
never block admission. On a refusal, they join **Ignored by this engine**,
grouped like issues by their message with quoted names replaced, their
diagnostic code kept, and their source as the location. Older images that send
this information as issues keep the heading-based categories above.

JSON and compact JSON refusals are one document on stderr, with `error`, `message`,
`suggestion`, `engine`, the complete `issues` list, and `groups` containing
`category`, `kind`, `count` and `locations`. They retain every issue regardless of
`--verbose`. They also include the raw `notes` as Stage reported them, including
`code`, `message`, `source` and `severity`, which can be a string, a number or a
value from a newer image. The `groups` list combines issues and notes.

For older images that return HTTP 404 or an unparsable status body, readiness
falls back to the previous behavior: wait for read-model registration output,
or for its 15-second grace period after the API starts answering. The runtime
engine is shown only when Stage reports it.

If the container stops before it gets there, the error it reported is shown
along with the last lines it wrote, and the command exits with a server error.
Run with `--verbose` to stream the container's output as it happens instead —
useful when the captured tail is not enough to tell what went wrong.

With `-o json` or `-o json-compact`, nothing is printed until the session is
ready, and then a single object is emitted with the resolved endpoints. It
also includes an `engine` field when Stage reports one (for example,
`"engine": "semantic"`) and a `notes` array, empty when the image reports none:

```json
{
  "status": "ready",
  "engine": "semantic",
  "notes": [],
  "path": "/work/invoicing",
  "eventModel": "Invoicing",
  "eventStore": "gentle-zephyr",
  "stageApi": "http://localhost:9090",
  "apiReference": "http://localhost:9090/scalar/v1",
  "workbench": "https://localhost:35000"
}
```

## Stopping

The command keeps running until you stop it with `Ctrl+C`. It then stops the
container, waits for Docker to remove it, and exits with `0` — so the prompt
comes back only once the sandbox is actually gone. A second `Ctrl+C` terminates
the command immediately, leaving whatever Docker is doing to finish on its own.
When the session ends by itself, the command exits with a server error if the
container failed.

Running `cratis run` again for the same project stops the existing Stage sandbox
and waits for Docker to remove it before starting the new one. Paths that resolve
to the same project directory, including through symlinks, count as the same
project. If another Cratis run holds a port you need and its project directory is
different or cannot be verified, the command reports the occupied port and the
mounted path when available. Review that sandbox before stopping it with
[`cratis stop`](stop.md). Containers that are not Cratis sandboxes are left alone.

## Running in the background

With `--detach` the command returns once the Stage is ready and leaves the
sandbox running, so a script or an agent can start it, probe it, and stop it
again. The JSON output carries the addresses and a `container` name; pass that
name to `cratis stop`.

```bash
cratis run ./screenplays --detach -o json
cratis stop cratis-stage-a1b2c3d4
```

## Verifying a model

`--verify` answers one question in one call: does this model work? It compiles
the model, checks Cratis target admission, starts a disposable Stage, runs the
model's specifications, optionally calls one command and one query, attempts to
stop the sandbox and confirm it is gone, then writes **one** report. Combine it
with `-o json`; stdout is exactly one JSON document.

```bash
cratis run ./screenplays --verify -o json
cratis run ./screenplays --verify -o json \
  --verify-command RegisterProject --verify-args '{"code":"abc"}' \
  --verify-query ProjectByCode --verify-params '{"code":"abc"}'
```

| Option | Description |
|---|---|
| `--verify` | Verify the model and write one report. Cannot be combined with `--detach` or `--engine eventmodel`. |
| `--verify-command <NAME>` | Call this command once on the running Stage. The name is as listed by the Stage's `/stage/routes`. |
| `--verify-args <JSON>` | The JSON object sent as the command's body. Defaults to `{}`. |
| `--verify-query <NAME>` | Call this query once on the running Stage. |
| `--verify-params <JSON>` | A JSON object of scalar values sent as the query string. |
| `--timeout <SECONDS>` | The budget up to and including the specifications and the calls. Defaults to `300`. Stopping the sandbox is outside it. |

Unless you set them, the Stage and workbench ports are free ports chosen for
the run, so verifications do not collide with a running sandbox.

### Steps

| Step | What it checks |
|---|---|
| `settings` | The options are consistent (for example no `--detach`, and `--packages` comes with `--package-set` naming a readable set). A missing package-set file gives exit code `1`; invalid options or package-set content give exit code `5`. Neither reaches Docker. |
| `compile` | The model compiles into an executable model. |
| `admission` | The Cratis target admits the model (the same check as `cratis screenplay validate --target cratis`). |
| `ready` | The Stage starts, becomes ready, and reports no refused artifact. |
| `specs` | The model's specifications pass. |
| `smoke` | The requested command and query calls succeed. Skipped when none is requested. |
| `stop` | The container is confirmed gone. This always runs when a sandbox was started, with `docker rm --force` as the last resort. Stopping the sandbox, waiting for background work and deleting temporary seed data each have separate time limits. Cleanup failures are reported here without changing the verification exit code. |

The first failing step ends the verification; later steps are reported as
`skipped`, except `stop`.

### Exit codes

| Code | Meaning |
|---|---|
| `0` | Verification passed. Check the `stop` step separately for cleanup failures. |
| `1` | A package-set file was not found, a specification failed, or a smoke call did not succeed. |
| `2` | Docker is unavailable. |
| `3` | The sandbox failed or the budget ran out. |
| `5` | The model or the options were refused: the options are invalid, it does not compile, the target does not admit it, or the Stage refused part of it. |
| `8` | Inconclusive or interrupted. |

### The report

```json
{
  "schema": "cratis.run.verify/1",
  "path": "/work/screenplays",
  "ok": false,
  "failedStep": "ready",
  "exitCode": 5,
  "durationMs": 9120,
  "timeoutSeconds": 300,
  "stage": { "image": "cratis/stage:6.79.0", "engine": "semantic", "container": "cratis-stage-a1b2c3d4", "api": "http://localhost:51234" },
  "steps": [
    { "name": "compile", "status": "passed", "ok": true, "durationMs": 40 },
    { "name": "ready", "status": "failed", "ok": false, "durationMs": 8000,
      "error": { "code": "STAGE-IMPL-002", "message": "...", "location": "application.play(7,7)" } }
  ]
}
```

`ok` is authoritative for verification; `stop` reports cleanup separately. Fields are only ever added to the schema. Each step has
`name`, `status` (`passed`, `failed` or `skipped`), `ok` and `durationMs`; a
failed step has an `error`, and steps carry their `diagnostics`, `outcome`,
`failures`, `calls` or `container` where they apply.

### Strictness

A Stage can report ready while it declines to execute some artifacts of the
model. A normal `cratis run` prints these as a non-blocking warning block and
includes them as `refusals` in `-o json`. `--verify` is stricter: any refused
artifact fails the `ready` step. Stages that do not report refusals in their
status are checked through their admission report instead; an admission report
that cannot be read also fails the step, because it can never mean admitted.

### Not supported yet

`--verify` does not yet handle models that use extensions, `authentication` or
`onboarding`; it refuses them with a validation error before anything starts.

The CLI's own CI (`scripts/test-screenplay-examples-on-stage.sh`) runs the `screenplay guide` example and a `screenplay scaffold records` model through `cratis run --verify` on the bundled Stage and fails the build unless every required verification step passes.

## Errors

| Condition | Result |
|---|---|
| The Stage is not ready within `--timeout` (always set with `--detach`, default `300`; foreground only when passed) | Server error (exit code `3`) — the container is stopped. |
| `--detach` with `authentication`, `onboarding`, extensions or `--sample-data` | Validation error (exit code `5`) — nothing is started. |
| `--engine` is not `eventmodel` or `semantic` | Settings validation error listing both values — nothing is started. |
| `--verify` and a step fails | One report, with the exit code of the failed step. |
| Stage reports `unsupported` | Validation error (exit code `5`) with all reported issues — the container is stopped. |
| `--timeout` is zero or negative | Validation error — nothing is started. |
| The folder contains no `.play` files | Validation error — nothing is started. |
| The file or folder does not exist, or the path is invalid | Validation error — nothing is started. |
| The file does not have a `.play` extension | Validation error — nothing is started. The folder it sits in is not used instead. |
| The path contains a colon, other than a Windows drive letter | Validation error — nothing is started. |
| The model declares `authentication` and the environment lacks keys it needs, or does not exist | Validation error (exit code `5`) listing the keys - never their values. Nothing is started. |
| The model has an extension that `screenplay.lock` does not pin, or whose publisher or reference the allow-list does not cover | Validation error (exit code `5`) naming the extension and what to change - nothing is started. |
| The model has extensions and the environment lacks a setting or secret they need | Validation error (exit code `5`) listing the keys - never their values. Nothing is started. |
| The target is a single `.play` file and the model has extensions | Validation error (exit code `5`): run the folder. |
| The model declares `onboarding` and a legal terms file does not exist | Validation error - nothing is started. |
| A container of the stack stops before the application answers | Server error with the last lines it wrote. Everything started is stopped and removed. |
| `docker` is not installed or not on `PATH` | Connection error with a hint to install Docker. |
