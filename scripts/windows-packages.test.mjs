// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { test, after } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('./windows-packages.mjs', import.meta.url));
const root = mkdtempSync(join(tmpdir(), 'cratis-windows-packages-'));
after(() => rmSync(root, { recursive: true, force: true }));

const x64Sha = 'ab'.repeat(32);
const arm64Sha = 'cd'.repeat(32);
const baseUrl = 'https://github.com/Cratis/cli/releases/download/v1.2.3';
let runs = 0;

function generate(overrides = {}) {
    const output = join(root, `run-${runs++}`);
    const values = { version: '1.2.3', 'x64-sha256': x64Sha, 'arm64-sha256': arm64Sha, 'base-url': baseUrl, output, ...overrides };
    const args = Object.entries(values).flatMap(([name, value]) => [`--${name}`, value]);
    const result = spawnSync(process.execPath, [script, ...args], { encoding: 'utf8' });
    const read = relative => readFileSync(join(output, relative), 'utf8');
    return { ...result, output, read };
}

test('writes WinGet manifests for both architectures from the release archives', () => {
    const { status, stderr, read } = generate();
    assert.equal(status, 0, stderr);

    const version = read('winget/Cratis.Cli.yaml');
    assert.match(version, /^PackageIdentifier: Cratis\.Cli$/m);
    assert.match(version, /^PackageVersion: "1\.2\.3"$/m);
    assert.match(version, /^ManifestType: version$/m);
    for (const [file, type] of [['Cratis.Cli.yaml', 'version'], ['Cratis.Cli.installer.yaml', 'installer'], ['Cratis.Cli.locale.en-US.yaml', 'defaultLocale']]) {
        assert.match(read(`winget/${file}`), new RegExp(`^# yaml-language-server: \\$schema=https://aka\\.ms/winget-manifest\\.${type}\\.1\\.9\\.0\\.schema\\.json\\n`));
    }

    const installer = read('winget/Cratis.Cli.installer.yaml');
    assert.match(installer, /^InstallerType: zip$/m);
    assert.match(installer, /^NestedInstallerType: portable$/m);
    assert.match(installer, /PortableCommandAlias: cratis$/m);
    assert.match(installer, /Architecture: x64\n {4}InstallerUrl: "https:\/\/github\.com\/Cratis\/cli\/releases\/download\/v1\.2\.3\/cratis-1\.2\.3-win-x64\.zip"\n {4}InstallerSha256: (AB){32}\n/);
    assert.match(installer, /Architecture: arm64\n {4}InstallerUrl: "https:\/\/github\.com\/Cratis\/cli\/releases\/download\/v1\.2\.3\/cratis-1\.2\.3-win-arm64\.zip"\n {4}InstallerSha256: (CD){32}\n/);

    const locale = read('winget/Cratis.Cli.locale.en-US.yaml');
    assert.match(locale, /^ManifestType: defaultLocale$/m);
    assert.match(locale, /^ReleaseNotesUrl: "https:\/\/github\.com\/Cratis\/cli\/releases\/tag\/v1\.2\.3"$/m);
    assert.match(locale, /^ShortDescription: ".+"$/m);
});

test('writes a Chocolatey package that installs the x64 archive with its checksum', () => {
    const { status, stderr, read } = generate();
    assert.equal(status, 0, stderr);

    const nuspec = read('chocolatey/cratis.nuspec');
    assert.match(nuspec, /<id>cratis<\/id>/);
    assert.match(nuspec, /<version>1\.2\.3<\/version>/);

    const install = read('chocolatey/tools/chocolateyInstall.ps1');
    assert.match(install, /Url64bit\s+= 'https:\/\/github\.com\/Cratis\/cli\/releases\/download\/v1\.2\.3\/cratis-1\.2\.3-win-x64\.zip'/);
    assert.match(install, /Checksum64\s+= '(AB){32}'/);
    assert.match(install, /Install-ChocolateyZipPackage/);
});

test('accepts a local file URL for the packaging smoke', () => {
    const { status, stderr, read } = generate({ 'base-url': 'file:///D:/a/_temp/packages/' });
    assert.equal(status, 0, stderr);
    assert.match(read('chocolatey/tools/chocolateyInstall.ps1'), /'file:\/\/\/D:\/a\/_temp\/packages\/cratis-1\.2\.3-win-x64\.zip'/);
});

for (const [name, overrides] of [
    ['a version with a quote', { version: "1.2.3'" }],
    ['a version with a newline', { version: '1.2.3\nInstallerUrl: https://example.com' }],
    ['a checksum that is not 64 hexadecimal characters', { 'x64-sha256': 'ab'.repeat(31) }],
    ['a non-hexadecimal arm64 checksum', { 'arm64-sha256': 'zz'.repeat(32) }],
    ['a plain http base URL', { 'base-url': 'http://github.com/Cratis/cli/releases/download/v1.2.3' }],
    ['a base URL with a quote', { 'base-url': "https://example.com/'; Remove-Item" }],
]) {
    test(`rejects ${name} without writing anything`, () => {
        const { status, output } = generate(overrides);
        assert.notEqual(status, 0);
        assert.ok(!existsSync(output) || readdirSync(output).length === 0, 'no package files are written');
    });
}
