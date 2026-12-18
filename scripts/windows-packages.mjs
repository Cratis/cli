#!/usr/bin/env node
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Writes the WinGet manifests and the Chocolatey package sources for one release of the native Windows archives
// (cratis-<version>-win-<arch>.zip, with cratis.exe at the root). The release pipeline and the Windows packaging
// smoke both use it, so the packages they produce cannot drift apart.
//
//   node scripts/windows-packages.mjs --version 1.2.3 --x64-sha256 <hex> --arm64-sha256 <hex> \
//     --base-url https://github.com/Cratis/cli/releases/download/v1.2.3 --output <directory>
//
// Every value ends up inside YAML, XML or a PowerShell string, so each one is validated against a strict pattern
// first and nothing is written when any of them is rejected.

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

export const wingetPackageIdentifier = 'Cratis.Cli';
export const chocolateyPackageId = 'cratis';
export const wingetManifestVersion = '1.9.0';

const versionPattern = /^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$/;
const sha256Pattern = /^[0-9a-fA-F]{64}$/;
const baseUrlPattern = /^(https:\/\/|file:\/\/\/)[A-Za-z0-9\-._~:/%+@]+$/;
const repositoryUrl = 'https://github.com/Cratis/cli';
const homepageUrl = 'https://www.cratis.io/cli/';
const licenseUrl = `${repositoryUrl}/blob/main/LICENSE`;
const issuesUrl = `${repositoryUrl}/issues`;

/**
 * Reads the package description from the CLI project, so every channel describes the CLI the same way.
 * @returns {string}
 */
export function cliDescription() {
    const project = readFileSync(new URL('../Source/Cli/Cli.csproj', import.meta.url), 'utf8');
    const [, description] = /<PackageDescription>([^<]+)<\/PackageDescription>/.exec(project) ?? [];
    if (!description) throw new Error('Source/Cli/Cli.csproj must declare PackageDescription');
    return description.trim();
}

/**
 * Validates the release values; throws with every problem listed.
 * @param {{version?: string, x64Sha256?: string, arm64Sha256?: string, baseUrl?: string, output?: string}} options
 */
export function validate(options) {
    const problems = [];
    if (!versionPattern.test(options.version ?? '')) problems.push('--version must be a version such as 1.2.3 or 1.2.3-beta.1');
    if (!sha256Pattern.test(options.x64Sha256 ?? '')) problems.push('--x64-sha256 must be 64 hexadecimal characters');
    if (!sha256Pattern.test(options.arm64Sha256 ?? '')) problems.push('--arm64-sha256 must be 64 hexadecimal characters');
    if (!baseUrlPattern.test(options.baseUrl ?? '')) problems.push('--base-url must be an https:// or file:/// URL without quotes or whitespace');
    if (!options.output) problems.push('--output is required');
    if (problems.length > 0) throw new Error(problems.join('\n'));
}

const yamlString = value => JSON.stringify(value);
const xml = value => value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

function archiveUrl(baseUrl, version, architecture) {
    return `${baseUrl.replace(/\/+$/, '')}/cratis-${version}-win-${architecture}.zip`;
}

/**
 * Builds the package files, keyed by their path relative to the output directory.
 * @param {{version: string, x64Sha256: string, arm64Sha256: string, baseUrl: string}} options
 * @param {string} description
 * @returns {Record<string, string>}
 */
export function packageFiles(options, description) {
    const { version } = options;
    const x64Url = archiveUrl(options.baseUrl, version, 'x64');
    const arm64Url = archiveUrl(options.baseUrl, version, 'arm64');
    const x64Sha256 = options.x64Sha256.toUpperCase();
    const arm64Sha256 = options.arm64Sha256.toUpperCase();
    const releaseNotesUrl = `${repositoryUrl}/releases/tag/v${version}`;
    const header = type =>
        `# yaml-language-server: $schema=https://aka.ms/winget-manifest.${type}.${wingetManifestVersion}.schema.json\n` +
        `PackageIdentifier: ${wingetPackageIdentifier}\nPackageVersion: ${yamlString(version)}\n`;
    const footer = type => `ManifestType: ${type}\nManifestVersion: ${wingetManifestVersion}\n`;

    return {
        [`winget/${wingetPackageIdentifier}.yaml`]:
            header('version') +
            'DefaultLocale: en-US\n' +
            footer('version'),

        [`winget/${wingetPackageIdentifier}.installer.yaml`]:
            header('installer') +
            'InstallerType: zip\n' +
            'NestedInstallerType: portable\n' +
            'NestedInstallerFiles:\n' +
            '  - RelativeFilePath: cratis.exe\n' +
            '    PortableCommandAlias: cratis\n' +
            'Installers:\n' +
            '  - Architecture: x64\n' +
            `    InstallerUrl: ${yamlString(x64Url)}\n` +
            `    InstallerSha256: ${x64Sha256}\n` +
            '  - Architecture: arm64\n' +
            `    InstallerUrl: ${yamlString(arm64Url)}\n` +
            `    InstallerSha256: ${arm64Sha256}\n` +
            footer('installer'),

        [`winget/${wingetPackageIdentifier}.locale.en-US.yaml`]:
            header('defaultLocale') +
            'PackageLocale: en-US\n' +
            'Publisher: Cratis\n' +
            `PublisherUrl: ${yamlString('https://www.cratis.io/')}\n` +
            `PublisherSupportUrl: ${yamlString(issuesUrl)}\n` +
            'PackageName: Cratis CLI\n' +
            `PackageUrl: ${yamlString(homepageUrl)}\n` +
            'License: MIT\n' +
            `LicenseUrl: ${yamlString(licenseUrl)}\n` +
            `ShortDescription: ${yamlString(description)}\n` +
            `Moniker: ${chocolateyPackageId}\n` +
            `ReleaseNotesUrl: ${yamlString(releaseNotesUrl)}\n` +
            footer('defaultLocale'),

        [`chocolatey/${chocolateyPackageId}.nuspec`]: `<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2015/06/nuspec.xsd">
  <metadata>
    <id>${chocolateyPackageId}</id>
    <version>${xml(version)}</version>
    <title>Cratis CLI</title>
    <authors>Cratis</authors>
    <owners>Cratis</owners>
    <projectUrl>${xml(homepageUrl)}</projectUrl>
    <licenseUrl>${xml(licenseUrl)}</licenseUrl>
    <requireLicenseAcceptance>false</requireLicenseAcceptance>
    <projectSourceUrl>${xml(repositoryUrl)}</projectSourceUrl>
    <packageSourceUrl>${xml(repositoryUrl)}</packageSourceUrl>
    <docsUrl>${xml(homepageUrl)}</docsUrl>
    <bugTrackerUrl>${xml(issuesUrl)}</bugTrackerUrl>
    <releaseNotes>${xml(releaseNotesUrl)}</releaseNotes>
    <tags>cratis chronicle event-sourcing cli</tags>
    <summary>${xml(description)}</summary>
    <description>${xml(description)}</description>
  </metadata>
  <files>
    <file src="tools\\**" target="tools" />
  </files>
</package>
`,

        // x64 only: Windows on Arm runs the x64 build under emulation. Chocolatey shims cratis.exe from the package
        // directory itself, so neither a shim nor an uninstall script is needed.
        'chocolatey/tools/chocolateyInstall.ps1': `$ErrorActionPreference = 'Stop'
$toolsDir = Split-Path -Parent $MyInvocation.MyCommand.Definition

$packageArgs = @{
  PackageName    = '${chocolateyPackageId}'
  UnzipLocation  = $toolsDir
  Url64bit       = '${x64Url}'
  Checksum64     = '${x64Sha256}'
  ChecksumType64 = 'sha256'
}

Install-ChocolateyZipPackage @packageArgs
`,
    };
}

/**
 * Validates the options and writes the package files under the output directory.
 * @param {{version: string, x64Sha256: string, arm64Sha256: string, baseUrl: string, output: string}} options
 * @returns {string[]} the written files
 */
export function writePackages(options) {
    validate(options);
    const files = packageFiles(options, cliDescription());
    return Object.entries(files).map(([relative, content]) => {
        const path = join(resolve(options.output), relative);
        mkdirSync(join(path, '..'), { recursive: true });
        writeFileSync(path, content, 'utf8');
        return path;
    });
}

function main(argv) {
    const { values } = parseArgs({
        args: argv,
        options: {
            version: { type: 'string' },
            'x64-sha256': { type: 'string' },
            'arm64-sha256': { type: 'string' },
            'base-url': { type: 'string' },
            output: { type: 'string' },
        },
        strict: true,
    });
    const written = writePackages({
        version: values.version,
        x64Sha256: values['x64-sha256'],
        arm64Sha256: values['arm64-sha256'],
        baseUrl: values['base-url'],
        output: values.output,
    });
    for (const path of written) console.log(path);
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    try {
        main(process.argv.slice(2));
    } catch (error) {
        console.error(error.message);
        process.exit(1);
    }
}
