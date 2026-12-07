// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Formats.Tar;
using System.Text;
using Cratis.Cli.Extensions.Verification;

namespace Cratis.Cli.Extensions.for_ExtensionPackageVerification;

public class when_the_laid_out_contract_differs_from_the_admitted_one : given.a_valid_package_with_recording_runtime_checks
{
    readonly string _marker = Guid.NewGuid().ToString("N");
    RecordingRuntimeCheck _frontend = null!;
    RecordingRuntimeCheck _backend = null!;
    ExtensionPackageVerification _verification = null!;

    void Establish()
    {
        _frontend = new(ExtensionVerifyCodes.FrontendCheck, ExtensionVerifyCodes.FrontendNotRun, VerifyStatus.Passed);
        _backend = new(ExtensionVerifyCodes.BackendCheck, ExtensionVerifyCodes.BackendNotRun, VerifyStatus.Passed);
        Write(_marker, string.Empty);

        using var layer = new MemoryStream();
        using (var writer = new TarWriter(layer, leaveOpen: true))
        {
            foreach (var file in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories))
            {
                writer.WriteEntry(file, "extension/" + Path.GetRelativePath(Folder, file).Replace('\\', '/'));
            }
        }

        var package = new RegistryPackage(ExtensionPackageKind.Oci, "ghcr.io/cratis/demo", "1.2.0", "sha256:aa", Encoding.UTF8.GetBytes(Contract + "\n"), [new("layer", "application/vnd.oci.image.layer.v1.tar", layer.ToArray())], null);
        _verification = new(new ExtensionVerifier(_frontend, _backend), (_, _, _, _) => Task.FromResult(package));
    }

    async Task Because() => Report = await _verification.VerifyReference("cratis/demo", null, null, new(CompilerVersion: "6.22.0"), CancellationToken.None);

    [Fact]
    void should_fail_the_digests_check_with_a_contract_hash_mismatch()
    {
        Check(ExtensionVerifyCodes.DigestsCheck).Status.ShouldEqual(VerifyStatus.Failed);
        Codes(ExtensionVerifyCodes.DigestsCheck).ShouldEqual([ExtensionVerifyCodes.ContractHashMismatch]);
    }

    [Fact] void should_mark_every_other_check_not_applicable() => Assert.All(
        ExtensionVerifyCodes.Checks.Where(check => check != ExtensionVerifyCodes.DigestsCheck),
        check => Check(check).Status.ShouldEqual(VerifyStatus.NotApplicable));

    [Fact] void should_not_run_the_frontend() => _frontend.Calls.ShouldEqual(0);
    [Fact] void should_not_run_the_backend() => _backend.Calls.ShouldEqual(0);
    [Fact] void should_not_leave_the_extracted_package_behind() => Assert.DoesNotContain(
        Directory.EnumerateDirectories(Path.Combine(Path.GetTempPath(), "cratis-extension-verify")),
        directory => File.Exists(Path.Combine(directory, _marker)));
}
