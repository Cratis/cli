// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import assert from 'node:assert/strict';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { parseArgs } from 'node:util';

function extract({ guide } = {}) {
    if (typeof guide !== 'string') throw new Error('screenplay guide JSON has no guide text');

    // Match Source/Cli.Specs/for_ScreenplayGuideCommand/given/GuideFence.cs.
    const examples = [];
    let opening = null;
    let body = [];
    for (const line of guide.split('\n')) {
        if (!line.startsWith('```')) {
            if (opening !== null) body.push(line);
        } else if (opening === null) {
            opening = line.slice(3).trim();
        } else {
            const separator = opening.indexOf(' ');
            const language = separator < 0 ? opening : opening.slice(0, separator);
            const marker = separator < 0 ? '' : opening.slice(separator + 1).replace(/^ +/, '');
            if (language === 'screenplay' && marker === '') examples.push(`${body.join('\n')}\n`);
            opening = null;
            body = [];
        }
    }
    if (examples.length === 0) throw new Error('the guide has no complete screenplay fence');
    return examples;
}

function check(json, smoke) {
    const report = JSON.parse(json);
    if (report?.schema !== 'cratis.run.verify/1') throw new Error('report schema is not cratis.run.verify/1');
    if (!Array.isArray(report.steps)) throw new Error('report has no steps array');

    const step = name => report.steps.find(candidate => candidate?.name === name);
    const stepFailure = (name, result) => {
        const detail = [result?.error?.code, result?.error?.message].filter(Boolean).join(' ');
        return new Error(`${name}: ${detail || (result ? `status is ${result.status}` : 'step is missing')}`);
    };
    if (report.ok !== true && report.failedStep) throw stepFailure(report.failedStep, step(report.failedStep));

    const required = ['compile', 'admission', 'ready', 'specs', ...(smoke ? ['smoke'] : []), 'stop'];
    for (const name of required) {
        const result = step(name);
        if (result?.status !== 'passed') throw stepFailure(name, result);
    }
    if (report.ok !== true) throw new Error('report ok is not true');
    if (report.exitCode !== 0) throw new Error(`report exitCode is ${report.exitCode}, expected 0`);

    const { selected, passed, unsupported } = step('specs');
    if (!Number.isInteger(selected) || selected <= 0 || passed !== selected || unsupported !== 0) {
        throw new Error(`specs: selected ${selected}, passed ${passed}, unsupported ${unsupported}; expected at least one spec and all to pass`);
    }
    return { readyMs: step('ready').durationMs, selected, passed };
}

function selfTest() {
    const complete = ['prose', '```screenplay ', 'domain Rooms', '', '```'];
    const diagnostic = ['```screenplay  expect PLAY0008', 'concept Active : Boolean', '```'];
    assert.deepEqual(extract({ guide: [...diagnostic, ...complete].join('\n') }), ['domain Rooms\n\n']);
    assert.throws(() => extract({ guide: [...diagnostic, '```screenplay', 'unfinished'].join('\n') }));
    assert.throws(() => extract({}));

    const passedStep = name => ({ name, status: 'passed' });
    const report = {
        schema: 'cratis.run.verify/1', ok: true, exitCode: 0,
        steps: [passedStep('compile'), passedStep('admission'), { ...passedStep('ready'), durationMs: 42 },
            { ...passedStep('specs'), selected: 3, passed: 3, unsupported: 0 }, passedStep('stop')],
    };
    const validate = (fixture, smoke = false) => check(JSON.stringify(fixture), smoke);
    const changeStep = (name, changes) => ({
        ...report, steps: report.steps.map(step => step.name === name ? { ...step, ...changes } : step),
    });
    assert.deepEqual(validate(report), { readyMs: 42, selected: 3, passed: 3 });
    assert.doesNotThrow(() => validate({ ...report, steps: [...report.steps, passedStep('smoke')] }, true));
    assert.throws(() => validate(report, true));
    assert.throws(() => validate({ ...report, steps: [...report.steps, { name: 'smoke', status: 'skipped' }] }, true));

    for (const name of ['compile', 'admission', 'ready', 'specs', 'stop']) {
        assert.throws(() => validate(changeStep(name, { status: 'failed' })));
        assert.throws(() => validate({ ...report, steps: report.steps.filter(step => step.name !== name) }));
    }
    for (const changes of [{ selected: 0, passed: 0 }, { passed: 2 }, { unsupported: 1 }]) {
        assert.throws(() => validate(changeStep('specs', changes)));
    }
    for (const changes of [{ ok: false }, { exitCode: 3 }, { schema: 'other' }]) {
        assert.throws(() => validate({ ...report, ...changes }));
    }
    assert.throws(() => check(`${JSON.stringify(report)}\n${JSON.stringify(report)}`));
    console.log('PASS screenplay example extraction and report checks');
}

const escapeMessage = value => value.replaceAll('%', '%25').replaceAll('\r', '%0D').replaceAll('\n', '%0A');
const read = path => readFileSync(path, 'utf8');
let label = 'guide';
try {
    const [command, ...args] = process.argv.slice(2);
    switch (command) {
        case '--self-test':
            selfTest();
            break;
        case 'extract': {
            const { values: { guide, out } } = parseArgs({ args, options: { guide: { type: 'string' }, out: { type: 'string' } } });
            if (!guide || !out) throw new Error('usage: extract --guide <guide.json> --out <dir>');
            for (const [index, model] of extract(JSON.parse(read(guide))).entries()) {
                const folder = join(out, `guide-${index + 1}`);
                mkdirSync(folder, { recursive: true });
                writeFileSync(join(folder, 'rooms.play'), model);
                console.log(folder);
            }
            break;
        }
        case 'check': {
            const { values: { report, name, smoke } } = parseArgs({
                args, options: { report: { type: 'string' }, name: { type: 'string' }, smoke: { type: 'boolean' } },
            });
            label = name || 'report';
            if (!report || !name) throw new Error('usage: check --report <report.json> --name <label> [--smoke]');
            const { readyMs, passed, selected } = check(read(report), smoke);
            console.log(`PASS ${label} (ready ${readyMs}ms, specs ${passed}/${selected})`);
            break;
        }
        default:
            throw new Error('usage: screenplay-examples.mjs extract|check|--self-test');
    }
} catch (error) {
    const title = escapeMessage(label).replaceAll(':', '%3A').replaceAll(',', '%2C');
    console.error(`::error title=Stage example ${title}::${escapeMessage(error.message)}`);
    process.exitCode = 1;
}
