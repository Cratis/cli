// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.for_ExtensionService;

public class when_reading_the_publisher_keys : Specification
{
    const string Publisher = "https://github.com/cratis";

    ExtensionProject _project;
    RegistryPackage _pinned;
    IReadOnlyDictionary<string, IReadOnlyList<string>> _keys;
    string _legacyKey;

    void Establish()
    {
        _project = new();
        _project.AllowPublisher();
        _pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        _project.Registry.With(_pinned);
        _project.Lock("2", _pinned);
        _project.Service().Restore(_project.Workspace(), true, CancellationToken.None).GetAwaiter().GetResult();
        _legacyKey = Convert.ToBase64String(ExtensionPackageFactory.PublicKeyOf("https://github.com/other"));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(_project.Cache.PathOf(_pinned.Digest))!, ExtensionService.KeyFileName), _legacyKey);
        _project.Registry.Fails = ExtensionFailureKind.Unreachable;
    }

    async Task Because() => _keys = await _project.Service().PublisherKeys(_project.Workspace(), CancellationToken.None);

    void Destroy() => _project.Dispose();

    [Fact] void should_hand_over_the_key_the_package_is_signed_with() => _keys[Publisher].Single().ShouldEqual(Convert.ToBase64String(ExtensionPackageFactory.PublicKeyOf(Publisher)));
    [Fact] void should_not_deliver_the_unverified_legacy_key() => _keys[Publisher].ShouldNotContain(_legacyKey);
}
