// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { chmodSync, copyFileSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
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

function releaseEnvironment(context) {
    const dir = mkdtempSync(join(tmpdir(), 'release-asset-fixtures-'));
    context.after(() => rmSync(dir, { recursive: true, force: true }));
    copyFileSync(new URL('./fixtures/gh', import.meta.url), join(dir, 'gh'));
    chmodSync(join(dir, 'gh'), 0o755);
    const output = join(dir, 'output');
    writeFileSync(output, '');
    return {
        ...process.env,
        PATH: `${dir}${delimiter}${process.env.PATH}`,
        RUNNER_TEMP: dir,
        GITHUB_OUTPUT: output,
        CRATIS_RELEASE_VERSION: version,
        RELEASE_ID: '123',
        RELEASE_TAG: `v${version}`,
        RELEASED_TAG: `v${version}`,
        RELEASE_COMMIT: commit
    };
}

function withGate(context) {
    const env = releaseEnvironment(context);
    return (mode, fixture) => spawnSync(process.execPath, [join(import.meta.dirname, 'verify-release-assets.mjs'), mode], {
        encoding: 'utf8',
        env: { ...env, RELEASE_ID: mode === 'drafts' ? '' : '123', RELEASE_FIXTURE: JSON.stringify(fixture) }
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

// Run the shell bodies that Actions actually invokes, with no live write credentials.
const workflow = readFileSync(new URL('../workflows/publish.yml', import.meta.url), 'utf8');

function workflowSteps(job) {
    return workflow.split(`\n  ${job}:\n`)[1].split(/\n  [a-z][\w-]*:\n/, 1)[0].split(/\n {6}- name: /).slice(1);
}

function stepScript(step) {
    const [, value, body] = step.match(/^ {8}run: ([^\n]+)\n((?: {10}[^\n]*\n|\n)*)/m);
    if (value.startsWith('*')) {
        const anchor = workflowSteps('release').find(candidate => candidate.includes(`run: &${value.slice(1)} |`));
        return stepScript(anchor);
    }
    return value.endsWith('|') ? body.replace(/^ {10}/gm, '') : value;
}

function bash(script, env) {
    return spawnSync('bash', ['-eo', 'pipefail', '-c', script], {
        encoding: 'utf8', cwd: new URL('../../', import.meta.url), env
    });
}

test('retry pushes symbols independently of packages already on NuGet', () => {
    const pushes = workflowSteps('publish').filter(step => step.includes('dotnet nuget push'));
    const dotnet = `dotnet() {
        [[ "$1 $2 $3" == 'nuget push --skip-duplicate' ]] || return 1
        [[ "$NUGET_API_KEY" == 'fixture-key' && "$*" != *"$NUGET_API_KEY"* ]] || return 1
        # NuGet skips both the upload and automatic symbol push for a duplicate .nupkg.
        case "$4" in *.nupkg) ;; *.snupkg) echo 'symbols uploaded' ;; *) return 1 ;; esac
    }`;
    const results = pushes.map(step => bash(`${dotnet}\n${stepScript(step)}`, {
        ...process.env,
        NUGET_OUTPUT: './Artifacts/NuGet',
        NUGET_API_KEY: step.includes('NUGET_API_KEY: ${{ steps.login.outputs.NUGET_API_KEY }}') ? 'fixture-key' : ''
    }));
    results.forEach(accept);
    assert.equal(results.map(result => result.stdout).join(''), 'symbols uploaded\n');
});

const nuGetUrls = ['cratis.cli', 'cratis.environments'].flatMap(packageId => [
    `https://api.nuget.org/v3-flatcontainer/${packageId}/${version}/${packageId}.nuspec`,
    `https://www.nuget.org/api/v2/symbolpackage/${packageId}/${version}`
]);

function checkNuGet(step, env, unavailable, responseStatus = 404) {
    const fixture = `
        $ErrorActionPreference = 'Stop'
        function Invoke-WebRequest($Uri, $MaximumRedirection, [switch]$SkipHttpErrorCheck, $ConnectionTimeoutSeconds, $OperationTimeoutSeconds) {
          if ($Uri -cnotin @(${nuGetUrls.map(url => `'${url}'`).join(', ')})) { throw "Unexpected URL: $Uri" }
          Write-Output "READ $Uri" | Out-Host
          $status = if ($Uri -ceq $env:NUGET_UNAVAILABLE) { ${responseStatus} } else { 200 }
          @{
            StatusCode = $status
            Content = "<package><metadata><repository commit='${commit}'/></metadata></package>"
            RawContentStream = [IO.MemoryStream]::new([byte[]]@(80, 75, 3, 4))
          }
        }
        function Start-Sleep { throw 'Unexpected retry.' }
    `;
    return spawnSync('pwsh', ['-NoLogo', '-NoProfile', '-NonInteractive', '-Command', `${fixture}\n${stepScript(step)}`], {
        encoding: 'utf8', env: { ...env, NUGET_UNAVAILABLE: unavailable }
    });
}

test('a successful push is not sufficient when NuGet cannot confirm the symbols', context => {
    const confirmation = workflowSteps('publish').find(step => step.includes('RELEASE_COMMIT: ${{ needs.release.outputs.commit }}'));
    const result = checkNuGet(confirmation, { ...releaseEnvironment(context), RELEASED_TAG: '' }, nuGetUrls[1], 403);
    reject(result, /HTTP 403/);
});

for (const [scenario, unavailable] of [['both packages and symbols', ''], ['missing package', nuGetUrls[0]], ['missing symbols', nuGetUrls[3]]]) {
    test(`already-released rerun checks NuGet: ${scenario}`, context => {
        const env = { ...releaseEnvironment(context), RELEASE_FIXTURE: '{}' };
        const steps = workflowSteps('release');
        const drafts = steps.find(step => step.includes('verify-release-assets.mjs drafts'));
        accept(bash(stepScript(drafts), env));
        const confirmation = steps.find(step => step.includes('id: confirm-nuget'));
        if (confirmation) assert.equal(confirmation.match(/^ {8}if: (.+)$/m)?.[1], drafts.match(/^ {8}if: (.+)$/m)?.[1]);
        const result = confirmation ? checkNuGet(confirmation, {
            ...env, RELEASE_COMMIT: readFileSync(env.GITHUB_OUTPUT, 'utf8').match(/^commit=([a-f0-9]{40})$/m)?.[1] ?? ''
        }, unavailable) : { status: 0, stdout: '', stderr: '' };
        if (unavailable) {
            reject(result, /HTTP 404/);
            assert.match(result.stdout, /Re-run failed jobs/);
        } else {
            accept(result);
            assert.deepEqual(result.stdout.match(/^READ .*$/gm)?.sort(), nuGetUrls.map(uri => `READ ${uri}`).sort());
        }
    });
}

test('a lost finalize response diagnoses the public release without allowing downstream publishing', context => {
    const env = { ...releaseEnvironment(context), RELEASE_FIXTURE: JSON.stringify({ draft: false }), FINALIZE_STATUS: 'failure' };
    const readBack = workflowSteps('publish-release').find(step => step.includes('id: public'));
    // Without an explicit status check, Actions skips the read-back after a failed finalize.
    const result = readBack.includes('if: always()') ? bash(stepScript(readBack), env) : { status: 1, stdout: '', stderr: '' };
    reject(result, /\[release-public-after-failed-finalize\]/);
    assert.equal(readFileSync(env.GITHUB_OUTPUT, 'utf8'), '');
});
