// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { copyFileSync, cpSync, lstatSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, join, relative, sep } from 'node:path';
import { crc32, deflateRawSync } from 'node:zlib';

const harness = import.meta.dirname;
const dosDate = 33; // 1980-01-01, midnight; ZIP's earliest supported date.
const version = 20; // ZIP 2.0 (deflate).
const deflate = 8;
const unix = 3;
const fileMode = 0o100644;

function rejectLink(root, path) {
    if (lstatSync(path).isSymbolicLink()) throw new Error(`Refusing a symbolic link in the harness: ${relative(root, path)}`);
}

function* files(root, directory = root) {
    // Sort by path segment, not locale, preserving the previous ZIP's traversal order.
    for (const name of readdirSync(directory).sort()) {
        const path = join(directory, name);
        const entry = lstatSync(path);
        if (entry.isSymbolicLink()) rejectLink(root, path);
        if (entry.isDirectory()) yield* files(root, path);
        else if (entry.isFile() && basename(path) !== '.package-lock.json') yield path;
    }
}

function writeHeader(header, offset, file) {
    header.writeUInt16LE(version, offset);
    header.writeUInt16LE(file.flags, offset + 2);
    header.writeUInt16LE(deflate, offset + 4);
    header.writeUInt16LE(dosDate, offset + 8);
    header.writeUInt32LE(file.crc, offset + 10);
    header.writeUInt32LE(file.compressed.length, offset + 14);
    header.writeUInt32LE(file.size, offset + 18);
    header.writeUInt16LE(file.name.length, offset + 22);
}

function localRecord(file) {
    const header = Buffer.alloc(30);
    header.writeUInt32LE(0x04034b50);
    writeHeader(header, 4, file);
    return Buffer.concat([header, file.name, file.compressed]);
}

function directoryRecord(file, offset) {
    const header = Buffer.alloc(46);
    header.writeUInt32LE(0x02014b50);
    header.writeUInt16LE((unix << 8) | version, 4);
    writeHeader(header, 6, file);
    header.writeUInt32LE(fileMode * 0x10000, 38);
    header.writeUInt32LE(offset, 42);
    return Buffer.concat([header, file.name]);
}

function zip(root) {
    const entries = [];
    const directory = [];
    let offset = 0;
    for (const path of files(root)) {
        const name = relative(root, path).split(sep).join('/');
        const content = readFileSync(path);
        const file = {
            name: Buffer.from(name),
            flags: /^[\x00-\x7f]*$/.test(name) ? 0 : 0x800,
            size: content.length,
            crc: crc32(content),
            compressed: deflateRawSync(content, { level: 9 }),
        };
        directory.push(directoryRecord(file, offset));
        const entry = localRecord(file);
        entries.push(entry);
        offset += entry.length;
    }
    const centralDirectory = Buffer.concat(directory);
    const end = Buffer.alloc(22);
    end.writeUInt32LE(0x06054b50);
    end.writeUInt16LE(entries.length, 8);
    end.writeUInt16LE(entries.length, 10);
    end.writeUInt32LE(centralDirectory.length, 12);
    end.writeUInt32LE(offset, 16);
    return Buffer.concat([...entries, centralDirectory, end]);
}

const root = mkdtempSync(join(tmpdir(), 'cratis-harness-'));
try {
    for (const name of ['package.json', 'package-lock.json', 'verify.mjs', 'THIRD-PARTY.md']) {
        const path = join(harness, name);
        rejectLink(harness, path);
        copyFileSync(path, join(root, name));
    }
    cpSync(join(harness, 'licenses'), join(root, 'licenses'), { recursive: true, dereference: false, verbatimSymlinks: true });
    const install = spawnSync('npm', ['ci', '--omit=dev', '--omit=optional', '--ignore-scripts', '--no-bin-links', '--no-audit', '--no-fund'], {
        cwd: root,
        stdio: 'inherit',
        shell: process.platform === 'win32',
    });
    if (install.error) throw install.error;
    if (install.status !== 0) throw new Error(`npm ci failed: ${install.status ?? install.signal}`);
    writeFileSync(join(harness, 'harness.zip'), zip(root));
} finally {
    rmSync(root, { recursive: true, force: true });
}
