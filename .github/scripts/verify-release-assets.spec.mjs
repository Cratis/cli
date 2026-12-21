// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { chmodSync, copyFileSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { delimiter, join } from 'node:path';
import { test } from 'node:test';

const version = '1.2.3';
const commit = 'a'.repeat(40);
const good = {
    draft: true,
    signer: 'Cratis/cli/.github/workflows/publish-native.yml',
    selfHosted: false,
    assets: ['osx-arm64.tar.gz', 'osx-x64.tar.gz', 'linux-arm64.tar.gz', 'linux-x64.tar.gz', 'win-arm64.zip', 'win-x64.zip']
        .map((archive, index) => ({
            id: 100 + index, name: `cratis-${version}-${archive}`, state: 'uploaded', size: archive.length, bytes: archive,
            digest: index === 0 ? null : `sha256:${createHash('sha256').update(archive).digest('hex')}`
        }))
};
const extra = [...good.assets, { ...good.assets[0], name: 'extra.txt', id: 106 }];

function withGate(context) {
    const dir = mkdtempSync(join(tmpdir(), 'release-asset-fixtures-'));
    context.after(() => rmSync(dir, { recursive: true, force: true }));
    copyFileSync(new URL('./fixtures/gh', import.meta.url), join(dir, 'gh'));
    chmodSync(join(dir, 'gh'), 0o755);
    return (mode, fixture) => spawnSync(process.execPath, [join(import.meta.dirname, 'verify-release-assets.mjs'), mode], {
        encoding: 'utf8',
        env: {
            ...process.env,
            PATH: `${dir}${delimiter}${process.env.PATH}`,
            RUNNER_TEMP: dir,
            CRATIS_RELEASE_VERSION: version,
            RELEASE_ID: mode === 'drafts' ? '' : '123',
            RELEASE_TAG: `v${version}`,
            RELEASED_TAG: `v${version}`,
            RELEASE_COMMIT: commit,
            RELEASE_FIXTURE: JSON.stringify(fixture)
        }
    });
}

function accept(result) {
    assert.equal(result.status, 0, result.stderr);
}

function reject(result, diagnostic) {
    assert.equal(result.status, 1, result.stdout + result.stderr);
    assert.match(result.stderr, diagnostic);
}

for (const [scenario, includeExpectedName] of [
    ['attested under another name', false],
    ['attested under the expected name only for a different digest', true]
]) {
    test(`verification rejects a swapped-platform archive ${scenario}`, context => {
        const mac = good.assets[0];
        const linux = good.assets.find(asset => asset.name === `cratis-${version}-linux-x64.tar.gz`);
        const sha256 = createHash('sha256').update(mac.bytes).digest('hex');
        const attestationSubjects = [{ name: mac.name, digest: { sha256 } }];
        if (includeExpectedName) {
            attestationSubjects.push({ name: linux.name, digest: { sha256: linux.digest.slice('sha256:'.length) } });
        }
        const assets = good.assets.map(asset => asset === linux ? {
            ...asset, bytes: mac.bytes, size: mac.size, digest: `sha256:${sha256}`, attestationSubjects
        } : asset);
        reject(withGate(context)('verify', { ...good, assets }), /\[attestation-subject-mismatch\]/);
    });
}

test('verification fails closed when attestation output is not JSON', context => {
    const [first, ...rest] = good.assets;
    const assets = [{ ...first, attestationOutput: '{' }, ...rest];
    reject(withGate(context)('verify', { ...good, assets }), /\[invalid-attestation-output\]/);
});

test('verified archives pass promotion recheck and public read-back', context => {
    const gate = withGate(context);
    accept(gate('verify', good));
    const selected = { id: 123, draft: true, target_commitish: commit };
    accept(gate('recheck', { ...good, releasePages: [[selected]] }));
    accept(gate('public', { ...good, draft: false }));
});

const unrelatedReleases = [
    { id: 124, draft: false, target_commitish: commit },
    { id: 125, draft: true, target_commitish: 'b'.repeat(40) }
];

test('rerun allows public releases and drafts for another commit', context => {
    accept(withGate(context)('drafts', { releasePages: [unrelatedReleases] }));
});

const competing = new RegExp(`${commit}: 126\\b`);
for (const mode of ['drafts', 'recheck']) {
    for (const hasCompetitor of [false, true]) {
        test(`${mode} ${hasCompetitor ? 'finds a competing draft' : 'allows unrelated releases'} after a large public history`, context => {
            const gate = withGate(context);
            if (mode === 'recheck') accept(gate('verify', good));
            const lastPage = [...unrelatedReleases];
            if (mode === 'recheck') lastPage.push({ id: 123, draft: true, target_commitish: commit });
            if (hasCompetitor) lastPage.push({ id: 126, draft: true, target_commitish: commit });
            // 200 public release bodies alone exceed the old 1 MiB stdout limit.
            const result = gate(mode, { ...good, publicReleaseCount: 200, releasePages: [lastPage] });
            if (hasCompetitor) reject(result, competing);
            else accept(result);
        });
    }

    for (const [kind, target, diagnostic] of [
        ['commit SHA', commit, competing],
        ['branch name', 'release/maintenance+fix', competing],
        ['tag name', 'stable/v1.2.3#candidate', competing],
        ['unresolvable ref', 'deleted/ref', /\[unresolved-draft-target\].*\b126\b/]
    ]) {
        test(`${mode} rejects a competing draft targeting a ${kind}`, context => {
            const gate = withGate(context);
            if (mode === 'recheck') accept(gate('verify', good));
            const competitor = { id: 126, draft: true, target_commitish: target };
            reject(gate(mode, { ...good, releasePages: [unrelatedReleases, [competitor]] }), diagnostic);
        });
    }
}

for (const [kind, changes, diagnostic] of [
    ['non-zero exit', { releaseListingFailure: 'non-zero exit' }, /\[draft-listing-failed\]/],
    ['invalid JSON', { releaseListingFailure: 'invalid JSON' }, /\[invalid-draft-listing\]/],
    ['missing draft ID', { releasePages: [[{ draft: true, target_commitish: commit }]] }, /\[invalid-draft-listing\]/],
    ['missing draft target', { releasePages: [[{ id: 126, draft: true }]] }, /\[unresolved-draft-target\].*\b126\b/]
]) {
    test(`rerun fails closed when the release listing has ${kind}`, context => {
        reject(withGate(context)('drafts', { releasePages: [unrelatedReleases], ...changes }), diagnostic);
    });
}

for (const [name, changes, reason] of [
    ['missing archive', { assets: good.assets.slice(1) }, /\[missing-archive\]/],
    ['extra asset on a second page', { assets: extra }, /\[extra-asset\]/],
    ['wrong signer workflow', { signer: 'Cratis/cli/.github/workflows/build.yml' }, /wrong-signer-workflow/],
    ['self-hosted runner', { selfHosted: true }, /self-hosted-runner/]
]) {
    test(`rejects ${name} during verification`, context => {
        reject(withGate(context)('verify', { ...good, ...changes }), reason);
    });
}

for (const mode of ['recheck', 'public']) {
    for (const [name, override] of [
        ['replaced ID', { id: 106 }],
        ['changed size', { size: 1 }],
        ['changed advertised digest', { digest: `sha256:${'f'.repeat(64)}` }],
        ['changed bytes without an advertised digest', { bytes: 'x'.repeat(good.assets[0].size) }]
    ]) {
        test(`${mode} rejects ${name}`, context => {
            const gate = withGate(context);
            accept(gate('verify', good));
            const assets = [{ ...good.assets[0], ...override }, ...good.assets.slice(1)];
            reject(gate(mode, { ...good, draft: mode !== 'public', assets }), /\[asset-changed\]/);
        });
    }
}

test('public read-back rejects a draft', context => {
    const gate = withGate(context);
    accept(gate('verify', good));
    reject(gate('public', good), /is not public/);
});
