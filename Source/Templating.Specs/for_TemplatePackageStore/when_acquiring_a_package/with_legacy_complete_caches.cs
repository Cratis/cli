// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_TemplatePackageStore.when_acquiring_a_package;

public class with_legacy_complete_caches : given_a_store
{
    [Theory]
    [InlineData("1.0.0")]
    [InlineData("1.2")]
    [InlineData("1.2.3-Beta.01+Build.A")]
    async Task should_not_reuse_an_unscoped_entry_and_leave_it_untouched(string version)
    {
        var legacy = Directory.CreateDirectory(Path.Combine(StoreRoot, "Test.Pkg", version)).FullName;
        await File.WriteAllTextAsync(Path.Combine(legacy, ".cratis-complete"), "legacy marker", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(legacy, "asset.txt"), "original", TestContext.Current.CancellationToken);
        var unavailable = new NuGetFeed("unavailable", Path.Combine(FeedRoot, "missing"));
        Store.AcquiredPackages(unavailable, "Test.Pkg").ShouldBeEmpty();
        Store.AcquiredPackages(Feed, "Test.Pkg").ShouldBeEmpty();
        var error = await Catch.Exception(() => Store.Acquire(unavailable, "Test.Pkg", version));
        error.ShouldNotBeNull();
        (await File.ReadAllTextAsync(Path.Combine(legacy, "asset.txt"), TestContext.Current.CancellationToken)).ShouldEqual("original");
    }

    [Fact]
    async Task should_ask_the_feed_rather_than_resolve_the_latest_from_a_legacy_entry()
    {
        var legacy = Directory.CreateDirectory(Path.Combine(StoreRoot, "Test.Pkg", "9.9.9")).FullName;
        await File.WriteAllTextAsync(Path.Combine(legacy, ".cratis-complete"), "legacy marker", TestContext.Current.CancellationToken);
        (await Store.ResolveVersion(Feed, "Test.Pkg", "*")).ShouldEqual("1.1.0");
    }
}
