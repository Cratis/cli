// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Cli.Extensions.Verification;

namespace Cratis.Cli.Extensions.for_ExtensionPackageVerification;

public class when_the_contract_is_a_titled_layer : given.a_valid_package
{
    ExtensionPackageVerification _verification = null!;

    void Establish()
    {
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";
        var layer = TarLayer.Build(true, new Dictionary<string, string>
        {
            ["extension/assets/icon.svg"] = svg,
            ["extension/assets/shot.svg"] = svg,
            ["extension/placeholders/card.html"] = File.ReadAllText(Path.Combine(Folder, "placeholders/card.html")),
            ["extension/frontend/index.js"] = "export {};",
            ["extension/backend/Demo.dll"] = "assembly"
        });
        var contract = Encoding.UTF8.GetBytes(Contract.Replace(".png", ".svg", StringComparison.Ordinal));
        var contractPart = new ArtifactPart($"blob-{Convert.ToHexString(SHA256.HashData(contract)).ToLowerInvariant()}", "text/plain", contract);
        var package = new RegistryPackage(ExtensionPackageKind.Oci, "ghcr.io/cratis/demo", "1.2.0", "sha256:aa", contract, [contractPart, new("layer", "application/vnd.oci.image.layer.v1.tar+gzip", layer)], null);
        _verification = new(Verifier, (_, _, _, _) => Task.FromResult(package));
    }

    async Task Because() => Report = await _verification.VerifyReference("cratis/demo", null, null, new(CompilerVersion: "6.22.0"), CancellationToken.None);

    [Fact] void should_verify_the_admitted_contract() => Report.Passed.ShouldBeTrue();
}
