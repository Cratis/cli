// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { once } from 'node:events';
import { appendFileSync, closeSync, createReadStream, mkdtempSync, openSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { createInterface } from 'node:readline';

const repo = 'Cratis/cli';
const signer = `${repo}/.github/workflows/publish-native.yml`;
const commitSha = /^[0-9a-f]{40}$/;
const maxBuffer = 16 * 1024 * 1024;
const {
    CRATIS_RELEASE_VERSION: version, RELEASE_ID: id, RELEASE_TAG: tag, RELEASED_TAG: releasedTag,
    RELEASE_COMMIT: commit, RUNNER_TEMP: temp
} = process.env;

function api(path, ...args) {
    return JSON.parse(execFileSync('gh', ['api', `repos/${repo}/${path}`, ...args], {
        encoding: 'utf8', maxBuffer, stdio: ['ignore', 'pipe', 'inherit']
    }));
}

function resolveCommit(ref, failure) {
    if (typeof ref !== 'string' || !ref) throw new Error(failure);
    const result = spawnSync('gh', ['api', `repos/${repo}/commits/${encodeURIComponent(ref)}`, '--jq', '.sha'], {
        encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe']
    });
    const sha = result.stdout?.trim();
    if (result.status !== 0 || !commitSha.test(sha)) throw new Error(failure);
    return sha;
}

function parseDraft(line) {
    let release;
    try {
        release = JSON.parse(line);
    } catch {
        throw new Error('[invalid-draft-listing] Release draft listing returned invalid JSON.');
    }
    if (!Number.isSafeInteger(release?.id) || release.id <= 0) {
        throw new Error('[invalid-draft-listing] Release draft did not report a valid ID.');
    }
    return release;
}

async function findCompetingDrafts(lines, target, selectedId) {
    const competing = [];
    for await (const line of lines) {
        const { id: draftId, target_commitish: ref } = parseDraft(line);
        const failure = `[unresolved-draft-target] Could not resolve the target commit for release draft ${draftId}. Review the draft before rerunning.`;
        if (typeof ref !== 'string' || !ref) throw new Error(failure);
        if (String(draftId) !== selectedId && resolveCommit(ref, failure) === target) competing.push(draftId);
    }
    return competing;
}

async function rejectCompetingDrafts(target, selectedId) {
    // gh filters each page before writing. Stream only the projected draft rows, never the release history.
    const listing = spawn('gh', ['api', `repos/${repo}/releases`, '--paginate', '--jq',
        '.[] | select(.draft == true) | {id, target_commitish}'], { stdio: ['ignore', 'pipe', 'inherit'] });
    const lines = createInterface({ input: listing.stdout, crlfDelay: Infinity });
    try {
        const [[status], competing] = await Promise.all([once(listing, 'close'), findCompetingDrafts(lines, target, selectedId)]);
        if (status !== 0) throw new Error('[draft-listing-failed] Could not list release drafts.');
        if (competing.length) {
            throw new Error(`Unpublished release draft(s) for commit ${target}: ${competing.join(', ')}. Review the drafts before rerunning.`);
        }
    } finally {
        lines.close();
        if (listing.exitCode === null && listing.signalCode === null) listing.kill();
    }
}

function requireRelease(publicOnly) {
    const release = api(`releases/${id}`);
    if (String(release.id) !== id || release.tag_name !== tag) throw new Error(`Release ${id} is not the expected release for ${tag}.`);
    if (publicOnly && release.draft !== false) throw new Error(`Release ${id} for ${tag} is not public.`);
    if (typeof release.draft !== 'boolean') throw new Error(`Release ${id} did not report its draft status.`);
    // A draft may not have a tag ref yet. After publication, check the actual tag target.
    const target = release.draft ? release.target_commitish : api(`commits/tags/${tag}`).sha;
    if (target !== commit) throw new Error(`Release ${id} for ${tag} does not point to ${commit}.`);
}

function requireUploaded({ name, id: assetId, size, state, digest }) {
    if (state !== 'uploaded') throw new Error(`Release asset ${name} is not uploaded.`);
    if (![assetId, size].every(value => Number.isSafeInteger(value) && value > 0)) {
        throw new Error(`Release asset ${name} lacks a valid ID or size.`);
    }
    if (digest != null && !/^sha256:[0-9a-f]{64}$/.test(digest)) throw new Error(`Release asset ${name} lacks a valid digest.`);
}

function exactAssets(names) {
    const assets = api(`releases/${id}/assets`, '--paginate', '--slurp').flat();
    const byName = new Map();
    const seenIds = new Set();
    for (const asset of assets) {
        if (!names.includes(asset.name)) throw new Error('[extra-asset] Release contains an unexpected asset.');
        if (byName.has(asset.name) || seenIds.has(asset.id)) throw new Error(`[duplicate-asset] Duplicate asset for ${asset.name}.`);
        requireUploaded(asset);
        byName.set(asset.name, asset);
        seenIds.add(asset.id);
    }
    return names.map(name => {
        if (!byName.has(name)) throw new Error(`[missing-archive] Release ${tag} is missing the uploaded asset ${name}.`);
        return byName.get(name);
    });
}

function hasArchiveSubject(result, name, sha256) {
    const subjects = result?.verificationResult?.statement?.subject;
    return Array.isArray(subjects) && subjects.some(subject => subject?.name === name && subject?.digest?.sha256 === sha256);
}

function verifyAttestation(path, name, sha256) {
    const output = execFileSync('gh', ['attestation', 'verify', path, '--repo', repo, '--signer-workflow', signer,
        '--source-digest', commit, '--deny-self-hosted-runners', '--format', 'json'], {
        encoding: 'utf8', maxBuffer, stdio: ['ignore', 'pipe', 'inherit']
    });
    let results;
    try {
        results = JSON.parse(output);
    } catch {
        throw new Error(`[invalid-attestation-output] Attestation verification for ${name} returned invalid JSON.`);
    }
    const matches = Array.isArray(results) && results.some(result => hasArchiveSubject(result, name, sha256));
    if (!matches) throw new Error(`[attestation-subject-mismatch] Attestation for ${name} does not name that archive.`);
}

async function downloadDigest({ id: assetId, name, size }, directory, attest) {
    const path = join(directory, name);
    const fd = openSync(path, 'w');
    try {
        const result = spawnSync('gh', ['api', `repos/${repo}/releases/assets/${assetId}`, '-H', 'Accept: application/octet-stream'], {
            stdio: ['ignore', fd, 'inherit']
        });
        if (result.status !== 0) throw new Error(`Could not download release asset ${name}.`);
    } finally {
        closeSync(fd);
    }
    if (statSync(path).size !== size) throw new Error(`[asset-changed] Size of ${name} differs from the release listing.`);
    const hash = createHash('sha256');
    for await (const chunk of createReadStream(path)) hash.update(chunk);
    const sha256 = hash.digest('hex');
    if (attest) verifyAttestation(path, name, sha256);
    rmSync(path);
    return `sha256:${sha256}`;
}

async function record(assets, directory) {
    const verified = [];
    for (const asset of assets) {
        const { name, id: assetId, size, digest } = asset;
        const sha = await downloadDigest(asset, directory, true);
        if (digest != null && digest !== sha) throw new Error(`[asset-changed] Digest of ${name} differs from the release listing.`);
        verified.push({ name, id: assetId, size, digest: sha });
    }
    return verified;
}

async function compare(assets, verified, directory) {
    for (const [index, asset] of assets.entries()) {
        const previous = verified[index];
        if (!previous || !['name', 'id', 'size'].every(key => previous[key] === asset[key])) {
            throw new Error(`[asset-changed] Asset ${asset.name} differs from the verified release.`);
        }
        const digest = asset.digest ?? await downloadDigest(asset, directory, false);
        if (previous.digest !== digest) throw new Error(`[asset-changed] Digest of ${asset.name} differs from the verified release.`);
    }
}

function diagnoseFinalize() {
    const failure = `Could not determine whether release ${id} went public after finalization failed. Inspect it before retrying.`;
    let release;
    try {
        release = api(`releases/${id}`);
    } catch {
        throw new Error(failure);
    }
    if (String(release?.id) !== id || typeof release.draft !== 'boolean') throw new Error(failure);
    if (!release.draft) {
        throw new Error(`[release-public-after-failed-finalize] Release ${id} is already public and needs manual intervention. Inspect the release and its assets before retrying.`);
    }
    console.log(`Release ${id} is still a draft after finalization failed.`);
}

function validateReleaseId() {
    if (!/^[1-9][0-9]*$/.test(id ?? '')) throw new Error('Expected a positive release ID before verifying release assets.');
}

function validateInputs(mode) {
    if (!['verify', 'recheck', 'public'].includes(mode)) throw new Error('Expected drafts, verify, recheck, public or diagnose as the release gate mode.');
    if (!temp) throw new Error('RUNNER_TEMP is required to record verified assets.');
    validateReleaseId();
    if (!commitSha.test(commit ?? '')) throw new Error('Expected a full release commit SHA.');
    if (!/^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9a-zA-Z.-]+)?$/.test(version ?? '') || tag !== `v${version}`) {
        throw new Error('Expected the release version and corresponding v-prefixed tag.');
    }
}

async function main(mode) {
    if (mode === 'drafts') {
        const failure = 'Could not confirm the commit for the published release tag.';
        if (!releasedTag) throw new Error(failure);
        const target = resolveCommit(`tags/${releasedTag}`, failure);
        await rejectCompetingDrafts(target);
        if (process.env.GITHUB_OUTPUT) appendFileSync(process.env.GITHUB_OUTPUT, `commit=${target}\n`);
        return;
    }
    if (mode === 'diagnose') {
        validateReleaseId();
        diagnoseFinalize();
        return;
    }
    validateInputs(mode);
    if (mode === 'recheck') await rejectCompetingDrafts(commit, id);
    const names = ['osx-arm64.tar.gz', 'osx-x64.tar.gz', 'linux-arm64.tar.gz', 'linux-x64.tar.gz', 'win-arm64.zip', 'win-x64.zip']
        .map(suffix => `cratis-${version}-${suffix}`);
    requireRelease(mode === 'public');
    const assets = exactAssets(names);
    const manifest = join(temp, 'verified-release-assets.json');
    const directory = mkdtempSync(join(temp, 'release-assets-'));
    try {
        if (mode === 'verify') {
            writeFileSync(manifest, JSON.stringify(await record(assets, directory)));
        } else {
            await compare(assets, JSON.parse(readFileSync(manifest, 'utf8')), directory);
        }
    } finally {
        rmSync(directory, { recursive: true });
    }
    console.log(`Checked ${assets.length} release assets for ${tag} (${mode}).`);
}

try {
    await main(process.argv[2]);
} catch (error) {
    console.error(`::error::${error.message}`);
    process.exitCode = 1;
}
