// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import {
    accessSync, closeSync, constants, existsSync, fstatSync, mkdirSync, mkdtempSync,
    openSync, readFileSync, readdirSync, readSync, realpathSync, rmSync, statSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { delimiter, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs, TextDecoder } from 'node:util';

const templateVersion = '1.9.2';
const backendEntries = {
    csharp: 'backend/Sample.dll',
    kotlin: 'backend/Sample.jar',
    go: 'backend/Sample',
    typescript: 'backend/index.js',
};
const stageBackends = new Set(['kotlin', 'go', 'typescript']);
const codeFrontends = new Set(['react', 'mount']);
const staticChecks = ['contract', 'manifest', 'contents', 'placeholders', 'compatibility'];
const rows = [
    ...[...Object.keys(backendEntries), 'none'].flatMap(backend =>
        ['react', 'mount', 'screenplay', 'none'].map(frontend => ({
            key: `extension/${backend}/${frontend}`,
            flags: ['--kind', 'extension', '--backend', backend, '--frontend', frontend],
            backend,
            frontend,
        }))),
    ...[...codeFrontends].map(component => ({
        key: `package/${component}`,
        flags: ['--kind', 'package', '--component', component],
        backend: 'none',
        frontend: component,
        npmPackage: true,
    })),
];

function selectRows(key) {
    if (key === undefined) return rows;
    const selected = rows.filter(row => row.key === key);
    assert.equal(selected.length, 1, `Unknown case: ${JSON.stringify(key)}`);
    return selected;
}

function requireComplete(requested, succeeded) {
    assert(requested.length > 0, 'No cases requested');
    assert.equal(new Set(requested).size, requested.length, 'Duplicate requested cases');
    assert.deepEqual([...succeeded].sort(), [...requested].sort(), 'Not all requested cases passed exactly once');
}

// Denylist: every change to a project the CLI compiles in (Cli.csproj and its
// project references) or to shared build inputs needs the leg. Only prose and
// test-only projects may skip it.
function isRelevantPath(path) {
    if (/\.md$/i.test(path) || /^Source\/[^/]+\.(?:Specs|Conformance)\//.test(path)) return false;
    return [
        /^scripts\/ci\/verify-generated-extensions\.mjs$/,
        /^\.github\/workflows\/build\.yml$/,
        /^global\.json$/,
        /^[^/]+\.(?:props|targets)$/,
        /^Source\/.*\.(?:props|targets)$/,
        /^Source\/(?:[^/]+\/)*(?:global\.json|nuget\.config)$/i,
        /^Source\/(?:Cli|Cli\.Generators|Templating|Environments|Affected)\//,
    ].some(pattern => pattern.test(path));
}

// The producer supplies git diff --name-only -z. An empty, unreadable or malformed
// diff cannot establish that this leg is safe to skip.
function extensionsRequired(diff) {
    if (!diff?.length) return true;
    let paths;
    try {
        paths = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(diff).split('\0');
    } catch {
        return true;
    }
    return paths.pop() !== '' || paths.some(path => !path || isRelevantPath(path));
}

function findCli() {
    const configured = process.env.CRATIS;
    if (configured !== undefined) {
        assert(isAbsolute(configured), 'CRATIS must name an absolute executable path');
        accessSync(configured, constants.X_OK);
        assert(statSync(configured).isFile(), 'CRATIS does not name an executable file');
        return configured;
    }
    for (const directory of (process.env.PATH ?? '').split(delimiter)) {
        const file = resolve(directory, 'cratis');
        if (!statSync(file, { throwIfNoEntry: false })?.isFile()) continue;
        try {
            accessSync(file, constants.X_OK);
            return file;
        } catch (error) {
            if (error.code !== 'EACCES') throw error;
        }
    }
    throw new Error('Set CRATIS to the absolute CLI executable, or put cratis on PATH');
}

function createWorkspace() {
    const temp = realpathSync(tmpdir());
    const checkout = realpathSync(fileURLToPath(new URL('../..', import.meta.url)));
    const fromCheckout = relative(checkout, temp);
    assert(fromCheckout === '..' || fromCheckout.startsWith(`..${sep}`) || isAbsolute(fromCheckout),
        'The temporary directory must be outside the CLI checkout');
    return mkdtempSync(join(temp, 'cratis-generated-extensions-'));
}

function assertPackageShape(root, row, file, exists) {
    const manifest = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));
    assert.equal(manifest.name, '@acme/sample');
    assert.equal(manifest.main, 'dist/index.js');
    assert(file('src/index.ts'), 'Missing npm entry source');
    assert.equal(file('src/SamplePanel.tsx'), row.frontend === 'react', 'Unexpected npm TSX shape');
    assert.equal(file('src/SamplePanel.ts'), row.frontend === 'mount', 'Unexpected npm TS shape');
    for (const path of ['backend', 'frontend', 'ui', 'scripts', 'Dockerfile', 'package-lock.json']) {
        assert(!exists(path), `Unexpected npm scaffold path: ${path}`);
    }
}

function assertOciShape(root, row, file, exists) {
    assert(file('scripts/build.sh') && file('Dockerfile') && !exists('package.json'), 'Expected an OCI scaffold');
    const selectedSources = [];
    if (row.backend !== 'none') selectedSources.push(`backend-${row.backend}`);
    if (codeFrontends.has(row.frontend)) selectedSources.push(`frontend-${row.frontend}`);
    const sourceDirs = exists('src')
        ? readdirSync(join(root, 'src'), { withFileTypes: true }).filter(entry => entry.isDirectory()).map(entry => entry.name)
        : [];
    assert.deepEqual(sourceDirs.sort(), selectedSources.sort(), 'Wrong OCI source directories');
    for (const [backend, entry] of Object.entries(backendEntries)) {
        assert.equal(file(entry), row.backend === backend, `Unexpected presence/absence of ${entry}`);
    }
    assert.equal(exists('ui'), row.frontend === 'screenplay', 'Wrong Screenplay source directory');
    if (row.frontend === 'screenplay') assert(file('ui/SamplePanel.play'), 'Missing Screenplay component source');
    assert.equal(file('frontend/index.js'), codeFrontends.has(row.frontend), 'Wrong OCI frontend entry');
}

function assertShape(root, row) {
    const file = path => statSync(join(root, path), { throwIfNoEntry: false })?.isFile() ?? false;
    const exists = path => existsSync(join(root, path));
    assert(file('contract.play'), 'Missing contract.play');
    const assertKind = row.npmPackage ? assertPackageShape : assertOciShape;
    assertKind(root, row, file, exists);
}

function assertExit(status, signal) {
    assert.equal(status, 0, signal ? `Terminated by ${signal}` : `Exited with status ${status}`);
}

function verifyReport(status, signal, stdout, row) {
    assertExit(status, signal);
    const report = JSON.parse(stdout);
    assert.equal(report.passed, true, 'Verification did not pass');
    assert(Array.isArray(report.checks), 'Missing verification checks');
    const checks = new Map(report.checks.map(check => [check.check, check]));
    assert.equal(checks.size, report.checks.length, 'Duplicate verification checks');
    const hasBackend = row.backend !== 'none';
    const expectedBackend = hasBackend ? 'skipped' : 'notapplicable';
    const expectedFrontend = codeFrontends.has(row.frontend) ? 'passed' : 'notapplicable';

    for (const name of staticChecks) assert.equal(checks.get(name)?.status, 'passed', `${name} must pass`);
    assert(['passed', 'notapplicable'].includes(checks.get('digests')?.status), 'Invalid digests status');
    assert.equal(checks.get('frontend')?.status, expectedFrontend, `frontend must be ${expectedFrontend}`);
    assert.equal(checks.get('backend')?.status, expectedBackend, `backend must be ${expectedBackend}`);

    assertReportDiagnostics(report.checks, hasBackend);
}

function assertReportDiagnostics(checks, hasBackend) {
    // Without --backend the only permitted warning or skip is the absent address.
    const warnings = [];
    for (const { check, status, diagnostics } of checks) {
        if (check !== 'backend') {
            assert(['passed', 'notapplicable'].includes(status), `Unexpected check status: ${check}:${status}`);
        }
        assert(Array.isArray(diagnostics), `Missing diagnostics: ${check}`);
        for (const diagnostic of diagnostics) {
            if (diagnostic.severity === 'info') continue;
            assert.equal(diagnostic.severity, 'warning', `Unexpected diagnostic: ${diagnostic.code}`);
            warnings.push([check, diagnostic.check, diagnostic.code]);
        }
    }
    assert.deepEqual(warnings, hasBackend ? [['backend', 'backend', 'EXTV070']] : [], 'Unexpected verification warnings');
}

function runCommand(executable, args, options, log) {
    const stdout = `${log}.stdout`;
    const stderr = `${log}.stderr`;
    const out = openSync(stdout, 'w');
    try {
        const err = openSync(stderr, 'w');
        try {
            const result = spawnSync(executable, args, { ...options, stdio: ['ignore', out, err] });
            if (result.error) throw result.error;
            return result;
        } finally {
            closeSync(err);
        }
    } finally {
        closeSync(out);
    }
}

function printLog(path) {
    if (!existsSync(path)) return;
    const fd = openSync(path, 'r');
    try {
        const size = fstatSync(fd).size;
        if (!size) return;
        const tail = Buffer.alloc(Math.min(size, 16 * 1024));
        const length = readSync(fd, tail, 0, tail.length, size - tail.length);
        console.error(`--- ${path.split(sep).at(-1)}${size > length ? ' (tail)' : ''} ---\n${tail.toString('utf8', 0, length)}`);
    } finally {
        closeSync(fd);
    }
}

function installAndBuild(row, run, root, env) {
    if (row.npmPackage) {
        run('npm-install', 'npm', ['install']);
        run('build', 'npm', ['run', 'build']);
        return;
    }
    run('build', 'bash', ['scripts/build.sh'], root, withStageSdk(row, env));
}

function withStageSdk(row, env) {
    if (!stageBackends.has(row.backend)) return env;
    const sdk = process.env.CRATIS_STAGE_SDK;
    assert(sdk && isAbsolute(sdk) && statSync(sdk, { throwIfNoEntry: false })?.isDirectory(),
        `${row.backend} needs CRATIS_STAGE_SDK pointing to the absolute Stage checkout`);
    return { ...env, CRATIS_STAGE_SDK: sdk };
}

function placeholdersFor(root, row) {
    const entries = [backendEntries[row.backend]];
    if (codeFrontends.has(row.frontend)) entries.push(row.npmPackage ? 'dist/index.js' : 'frontend/index.js');
    return entries.filter(Boolean).map(entry => [entry, readFileSync(join(root, entry))]);
}

function verifyRow(cli, workspace, row) {
    const caseDir = join(workspace, row.key);
    const root = join(caseDir, 'Sample');
    const logs = join(caseDir, 'logs');
    mkdirSync(logs, { recursive: true });
    const env = { ...process.env };
    delete env.CRATIS_STAGE_SDK;
    delete env.CRATIS_SCENE_SDK;
    let phase;
    let log;
    function command(name, executable, args, cwd = root, commandEnv = env) {
        phase = name;
        log = join(logs, name);
        console.log(`[${row.key}] ${phase}: ${[executable, ...args].map(arg => JSON.stringify(arg)).join(' ')}`);
        return runCommand(executable, args, { cwd, env: commandEnv }, log);
    }
    function run(...args) {
        const { status, signal } = command(...args);
        assertExit(status, signal);
    }

    try {
        run('generate', cli, ['extension', 'new', '--version', templateVersion, '--no-prompts',
            '--name', 'Sample', '--publisher', 'acme', '--output', root, ...row.flags], caseDir);
        phase = 'shape before build';
        assertShape(root, row);
        const placeholders = placeholdersFor(root, row);

        phase = 'build prerequisites';
        installAndBuild(row, run, root, env);
        phase = 'built entries';
        for (const [entry, placeholder] of placeholders) {
            const built = readFileSync(join(root, entry));
            assert(built.length > 0 && !built.equals(placeholder), `Build did not replace ${entry}`);
        }
        if (row.frontend === 'screenplay') run('screenplay-validate', cli, ['screenplay', 'validate', join(root, 'ui')]);

        const verifyArgs = ['extension', 'verify', root, '-o', 'json'];
        if (row.backend === 'none') verifyArgs.push('--strict');
        if (codeFrontends.has(row.frontend)) verifyArgs.push('--run-frontend');
        const { status, signal } = command('verify', cli, verifyArgs);
        verifyReport(status, signal, readFileSync(`${log}.stdout`, 'utf8'), row);
        console.log(`[${row.key}] passed`);
        return true;
    } catch (error) {
        console.error(`[${row.key}] ${phase}: ${error.message}`);
        if (log) {
            printLog(`${log}.stdout`);
            printLog(`${log}.stderr`);
        }
        return false;
    } finally {
        rmSync(caseDir, { recursive: true, force: true });
    }
}

function selfTest() {
    const all = selectRows();
    const keys = all.map(row => row.key);
    assert.equal(keys.length, 22);
    requireComplete(keys, keys);
    assert.equal(all.filter(row => codeFrontends.has(row.frontend)).length, 12);
    assert.equal(all.filter(row => row.backend !== 'none').length, 16);
    for (const key of keys) assert.deepEqual(selectRows(key).map(row => row.key), [key]);
    for (const key of ['', 'extension/rust/none']) assert.throws(() => selectRows(key));
    assert.throws(() => requireComplete(keys, keys.slice(1)));
    assert.throws(() => requireComplete(keys, [...keys, keys[0]]));
    assert.throws(() => requireComplete([], []));

    function reportFor(row) {
        const check = (check, status, diagnostics = []) => ({ check, status, diagnostics });
        return { passed: true, checks: [
            ...staticChecks.map(name => check(name, 'passed')),
            check('frontend', codeFrontends.has(row.frontend) ? 'passed' : 'notapplicable'),
            row.backend === 'none'
                ? check('backend', 'notapplicable')
                : check('backend', 'skipped', [{ check: 'backend', severity: 'warning', code: 'EXTV070' }]),
            check('digests', 'notapplicable'),
        ] };
    }
    for (const row of all) verifyReport(0, null, JSON.stringify(reportFor(row)), row);
    const [react] = selectRows('extension/none/react');
    const good = JSON.stringify(reportFor(react));
    assert.throws(() => verifyReport(5, null, good, react));
    for (const [name, status] of [['frontend', 'notapplicable'], ['digests', 'skipped'], ['manifest', 'failed']]) {
        const bad = reportFor(react);
        bad.checks.find(check => check.check === name).status = status;
        assert.throws(() => verifyReport(0, null, JSON.stringify(bad), react));
    }
    const [go] = selectRows('extension/go/none');
    const unexpectedWarning = reportFor(go);
    unexpectedWarning.checks.find(check => check.check === 'backend').diagnostics[0].code = 'EXTV060';
    assert.throws(() => verifyReport(0, null, JSON.stringify(unexpectedWarning), go));

    const relevant = [
        'scripts/ci/verify-generated-extensions.mjs', '.github/workflows/build.yml', 'global.json',
        'Directory.Packages.props', 'Source/Directory.Build.targets', 'Source/Cli/Commands/Extension/NewExtensionCommand.cs',
        'Source/Cli/Extensions/Verification/Frontend/Harness/verify.mjs', 'Source/Cli/Templates/Template.cs',
        'Source/Cli/Templating/TemplatePackageSource.cs', 'Source/Cli/Registration/ExtensionBranch.cs',
        'Source/Cli/Program.cs', 'Source/Cli/Cli.csproj', 'Source/Cli.Generators/Generator.cs',
        'Source/Templating/Packages/TemplatePackageStore.cs', 'Source/Cli/Commands/Screenplay/ValidateScreenplayCommand.cs',
        'Source/Cli/Commands/Render/WorkspaceFile.cs', 'Source/Cli/Commands/Render/CratisRenderAdmission.cs',
        'Source/Cli/Commands/Screenplay/ScreenplayMcpRoot.cs', 'Source/Cli/Commands/Arc/ArcCommand.cs',
        'Source/Cli/Commands/Environments/EnvironmentsCommand.cs', 'Source/Environments/EnvironmentStore.cs',
        'Source/Affected/AffectedProjects.cs', 'Source/Cli/Extensions/Verification/Frontend/Harness/package.json',
    ];
    const irrelevant = [
        'Documentation/reference/extension-verify.md', 'Source/Cli/Extensions/README.md',
        'Source/Cli.Specs/Extensions/Spec.cs', 'Source/Templating.Specs/Fixture/Directory.Build.props',
        'Source/Environments.Specs/Store/Spec.cs', 'Source/Affected.Specs/Spec.cs',
        'Source/Templating.Conformance/Case.cs', 'Integration/Chronicle/Chronicle.csproj', 'Documentation/notes\nSource/Cli/Program.cs',
    ];
    const diff = (...paths) => Buffer.from(`${paths.join('\0')}\0`);
    assert.equal(extensionsRequired(diff(...irrelevant)), false);
    for (const path of relevant) {
        assert.equal(extensionsRequired(diff(path)), true, path);
        assert.equal(extensionsRequired(diff(irrelevant[0], path)), true, path);
    }
    for (const path of irrelevant) assert.equal(extensionsRequired(diff(path)), false, path);
    for (const input of [undefined, Buffer.alloc(0), diff(''), Buffer.from(irrelevant[0]), Buffer.from([0xff, 0])]) {
        assert.equal(extensionsRequired(input), true);
    }
    console.log(`Self-test passed: ${keys.length} unique cases, report rejection, and changed-path classification`);
}

function main() {
    const { values } = parseArgs({ options: {
        case: { type: 'string' },
        'self-test': { type: 'boolean' },
        'changed-paths': { type: 'boolean' },
    } });
    assert(Object.keys(values).length <= 1, 'Use only one of --case, --self-test or --changed-paths');
    if (values['changed-paths']) {
        console.log(extensionsRequired(readFileSync(0)));
        return;
    }
    if (values['self-test']) {
        selfTest();
        return;
    }

    const requested = selectRows(values.case);
    const cli = findCli();
    const workspace = createWorkspace();
    const succeeded = [];
    console.log(`Generating from Cratis.Templates.Extensions ${templateVersion}`);
    try {
        for (const row of requested) {
            if (verifyRow(cli, workspace, row)) succeeded.push(row.key);
        }
    } finally {
        rmSync(workspace, { recursive: true, force: true });
    }
    console.log(`${succeeded.length}/${requested.length} generated extension cases passed (no backend handshake)`);
    try {
        requireComplete(requested.map(row => row.key), succeeded);
    } catch (error) {
        console.error(error.message);
        process.exitCode = 1;
    }
}

try {
    main();
} catch (error) {
    console.error(error.message);
    process.exitCode = 2;
}
