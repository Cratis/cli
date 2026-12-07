// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification;

namespace Cratis.Cli.Extensions.for_ExtensionPackageExtractor;

public class when_extracting_a_package_with_a_duplicate_entry : Specification
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "cratis-specs-extension-extract", Guid.NewGuid().ToString("N"));
    RegistryPackage _package = null!;
    Exception? _failure;

    void Establish()
    {
        var layer = TarLayer.Build(true, new Dictionary<string, string>
        {
            ["extension/contract.play"] = "a",
            ["./extension/contract.play"] = "b"
        });
        _package = new(ExtensionPackageKind.Oci, "ref", "1.0.0", "sha256:aa", [], [new("layer", "application/vnd.oci.image.layer.v1.tar+gzip", layer)], null);
    }

    void Because() => _failure = Catch.Exception(() => ExtensionPackageExtractor.Extract(_package, _folder));

    void Destroy() => Directory.Delete(_folder, true);

    [Fact] void should_refuse_the_package() => _failure.ShouldBeOfExactType<InvalidDataException>();
}
