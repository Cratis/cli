// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions;
using Cratis.Environments;
using Cratis.Environments.Secrets;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.for_RunInputContainment.given;

public class an_extension_capable_model : an_onboarding_model
{
    string? _previousCache;

    void Establish() => _previousCache = Environment.GetEnvironmentVariable(ExtensionCache.EnvironmentVariable);

    protected async Task ConfigureRun(bool extensions, CancellationToken cancellationToken)
    {
        await UseLegalDocument("terms.md", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_folder, "terms.md"), Terms, cancellationToken);
        if (!extensions) return;

        const string extensionModel = "\nconcept Money : String\n\nsecret StripeKey\n  description \"The Stripe secret key\"\n\n" +
            "system Payments\n  extension \"cratis/stripe\" version 2\n  setting secretKey from secret StripeKey\n";
        await File.AppendAllTextAsync(Path.Combine(_folder, "invoicing.play"), extensionModel, cancellationToken);
        var environment = ProjectEnvironment.Open(_project, "development", PassphraseSources.Fixed("spec passphrase"));
        await environment.SetAsync("secrets.StripeKey", "example-key", secret: true, cancellationToken);
        await environment.SetAsync("extensions.npm.registry", "https://registry.example.com", secret: true, cancellationToken);

        var cache = new ExtensionCache(Path.Combine(_project.ProjectRoot, "cache"));
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, cache.Root);
        var package = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        var publisher = package.Signature!.Publisher;
        var allowed = new ExtensionAllowList([]);
        allowed.Add(_project.ProjectRoot, new(publisher, ExtensionPackageFactory.FingerprintOf(publisher)));
        var locked = new ExtensionLock([new("cratis/stripe", "2", package.Resolved, package.Version, package.Digest, ExtensionHashes.Of(package.Contract), publisher)]);
        await File.WriteAllTextAsync(Path.Combine(_folder, ExtensionLock.FileName), locked.Format(), cancellationToken);
        var trust = new ExtensionTrust(allowed, _project.ProjectRoot, new FixedPublisherPrompt());
        var packages = new ExtensionPackages(new InMemoryExtensionRegistry().With(package), null, new VendoredExtensionStore(Path.Combine(_folder, "extensions")), trust);
        var report = await new ExtensionService(packages, cache).Restore(ExtensionWorkspace.Load(_folder), true, cancellationToken);
        report.Succeeded.ShouldBeTrue();
    }

    void Destroy() => Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _previousCache);
}
