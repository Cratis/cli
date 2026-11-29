// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { JSDOM } from 'jsdom';
import { isValidElementType } from 'react-is';

const frame = 'CRATIS_EXTENSION_VERIFY ';
const write = process.stdout.write.bind(process.stdout);
const stringify = JSON.stringify;
const platforms = new Set(['web', 'ios', 'android', 'desktop']);

function compare(expected, exports) {
    const problems = [];
    const names = new Set(expected.map(component => component.name));
    for (const name of Object.keys(exports).sort()) {
        if (!names.has(name)) problems.push(`Unexpected component '${name}': expected no export, got an export.`);
    }
    for (const { name, kind, platforms: declared } of expected) {
        if (!Object.hasOwn(exports, name)) {
            problems.push(`Missing component '${name}': expected ${kind} on [${declared}], got no export.`);
            continue;
        }
        const actual = exports[name];
        if (actual?.kind !== kind) {
            problems.push(`Component '${name}' kind: expected '${kind}', got '${String(actual?.kind)}'.`);
            continue;
        }
        if (!hasImplementation(actual)) problems.push(`Component '${name}': expected a ${kind} implementation, got no valid implementation.`);
        if (!matchesPlatforms(kind, declared, actual.platforms)) {
            problems.push(`Component '${name}' platforms: expected [${declared}], got ${stringify(actual.platforms) ?? 'undefined'}.`);
        }
    }
    return problems;
}

function hasImplementation(definition) {
    if (definition.kind === 'mount') return typeof definition.mount === 'function';
    const component = definition.component;
    return typeof component === 'function' ||
        (component !== null && typeof component === 'object' && isValidElementType(component));
}

function matchesPlatforms(kind, expected, actual) {
    return Array.isArray(actual) && actual.length > 0 && actual.length === expected.length &&
        new Set(actual).size === actual.length && actual.every(platform => platforms.has(platform) && expected.includes(platform)) &&
        (kind !== 'react' || (actual.length === 1 && actual[0] === 'web'));
}

function installDom(window) {
    for (const name of ['window', 'self', 'document', 'navigator', 'location', 'HTMLElement', 'Element', 'Node',
        'Event', 'CustomEvent', 'MutationObserver', 'getComputedStyle', 'requestAnimationFrame', 'cancelAnimationFrame']) {
        const value = window[name];
        const bound = ['getComputedStyle', 'requestAnimationFrame', 'cancelAnimationFrame'].includes(name);
        Object.defineProperty(globalThis, name, { configurable: true, writable: true, value: bound ? value.bind(window) : value });
    }
}

const { entry, components } = JSON.parse(readFileSync(process.argv[2], 'utf8'));
const dom = new JSDOM('<!doctype html>', { url: 'http://localhost/', pretendToBeVisual: true });
const close = dom.window.close.bind(dom.window);
let problems;
try {
    installDom(dom.window);
    problems = compare(components, await import(pathToFileURL(entry).href));
} catch (error) {
    problems = [`Could not inspect the frontend entry: ${String(error).slice(0, 1024)}`];
} finally {
    close();
}
write(`\n${frame}${stringify({ version: 1, problems })}\n`);
