---
title: Find a missing projection with the Cratis CLI
description: Trace a missing projection from its event store definition to the read model, the linked observer, and the stored data, using read-only Cratis CLI commands.
---

<a id="find-a-missing-projection"></a>

A read model you expect is not there or looks wrong. Before you replay anything, find out which part of
the chain is missing: the projection definition, the read model, the observer in the namespace, or the
stored data. Every command on this page only reads.

Confirm the server, event store and namespace in your [context](../context/index.md) first. The
examples use event store `myapp` and namespace `Default`; replace them with yours.

## 1. Confirm the event store and namespace

```bash
cratis chronicle event-stores list --output plain
cratis chronicle namespaces list -e myapp --output plain
```

If the expected name is missing, you are looking at the wrong server or the application has not
registered there. If a command fails, fix access or connectivity first.

## 2. Find the projection definition

```bash
cratis chronicle projections list -e myapp --output plain
```

Projection definitions belong to the event store. `--namespace` does not narrow the list. If the
definition is missing, the application did not register it with this event store, and replay cannot
create it. Ask the application owner.

Show one definition by its identifier:

```bash
cratis chronicle projections show my-projection-id -e myapp -o json
```

The result has `identifier`, `containerName` and `declaration`. The `declaration` is a serialized
string. Read it to find the event mappings and the target read model. An unknown identifier returns
not found.

## 3. Find the read model and its owner

```bash
cratis chronicle read-models list -e myapp -o json
```

Find the read model the projection targets. Note its `identifier`, `generation`, `observerIdentifier`,
`owner` and `queryable`. The display name, container name and projection identifier are different
things; use the `identifier` for later commands.

If `queryable` is `false` (the `owner` is `Client`), the application stores that read model, not
Chronicle. `read-models get` and `instances` cannot return it. Continue with the application owner.

## 4. Check the observer in the namespace

```bash
cratis chronicle observers list -e myapp -n Default --output plain
cratis chronicle observers show my-observer-id -e myapp -n Default -o json
```

Use the `observerIdentifier` from step 3. A definition can exist while its observer is not running in
this namespace. If there is no matching observer, recheck the namespace and the application's
registration.

## 5. Check the events and the failures

Check that the events the projection maps from were written. Start near the tail, as
[Verify events were appended](./verify-events-were-appended.md) shows, instead of reading the whole log.

Then check whether the observer failed on one of them:

```bash
cratis chronicle failed-partitions list --observer my-observer-id -e myapp -n Default --output plain
```

For a partition in the list, read the failure:

```bash
cratis chronicle failed-partitions show my-observer-id user-42 --detailed -e myapp -n Default
```

An empty list means no partition of this observer is failed. It does not show that the events were
processed; compare the observer's `lastHandledEventSequenceNumber` from step 4 with the event log tail.

## 6. Read a small amount of data

For a queryable read model, look up one key you know from the model's mapping:

```bash
cratis chronicle read-models get my-model-id user-42 -e myapp -n Default -o json
```

If you do not know a key, read one small page:

```bash
cratis chronicle read-models instances my-model-id --page 0 --page-size 5 -e myapp -n Default -o json
```

The page response has `totalCount`, `page`, `pageSize` and `instances`. An empty page means the read
model has no instances. For `get`, a not-found result means no instance exists for that key. Neither
means the query failed. Stop after one lookup.

## If recovery is needed

Everything above only reads. Recovery changes state, needs agreement with the owner of the system, and
the commands ask for confirmation first:

- A failed or quarantined partition: [Fix a stuck observer](./fix-a-stuck-observer.md) (`retry-partition`,
  `clear-partition-quarantine`, `replay-partition`).
- A projection whose mapping changed: [Replay a projection](./replay-a-projection.md) (`replay`).

A missing definition or a client-owned read model is not fixed by any of these. It needs the application.

## Done when

You know where the chain breaks: the registration, the namespace runtime, the application that owns the
read model, a missing key, or the stored state. Finding the break does not approve a recovery. Agree on
retry, replay or quarantine changes separately.
