// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Compression;
using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_TemplatePackageStore.when_acquiring_a_package;

public class with_feed_scoped_caches : given_a_store
{
    NuGetFeed _other = null!;
    string _otherRoot = null!;

    void Establish()
    {
        _otherRoot = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cratis-specs-feed", Guid.NewGuid().ToString("N"))).FullName;
        _other = new NuGetFeed("other", _otherRoot);
    }

    [Fact]
    async Task should_keep_the_same_id_and_version_from_two_feeds_apart()
    {
        PublishDifferent(_otherRoot, "Test.Pkg", "1.0.0", "from other");
        var first = await Store.Acquire(Feed, "Test.Pkg", "1.0.0");
        var second = await Store.Acquire(_other, "Test.Pkg", "1.0.0");
        first.ShouldNotEqual(second);
        (await File.ReadAllTextAsync(Path.Combine(first, "Test.Pkg", ".template.config", "template.json"), TestContext.Current.CancellationToken)).ShouldContain("Test Pkg");
        (await File.ReadAllTextAsync(Path.Combine(second, "Test.Pkg", ".template.config", "template.json"), TestContext.Current.CancellationToken)).ShouldContain("from other");
    }

    [Fact]
    async Task should_not_serve_another_feeds_cache_when_the_requested_feed_cannot_deliver()
    {
        await Store.Acquire(Feed, "Test.Pkg", "1.0.0");
        var error = await Catch.Exception(() => Store.Acquire(_other, "Test.Pkg", "1.0.0"));
        error.ShouldNotBeNull();
        Directory.Exists(Path.Combine(ScopeRoot(_other), "Test.Pkg", "1.0.0")).ShouldBeFalse();
    }

    [Fact]
    async Task should_resolve_the_latest_version_per_feed()
    {
        SeedCache(Feed, "Test.Pkg", "3.0.0");
        SeedCache(_other, "Test.Pkg", "1.5.0");
        (await Store.ResolveVersion(Feed, "Test.Pkg", "*")).ShouldEqual("3.0.0");
        (await Store.ResolveVersion(_other, "Test.Pkg", "*")).ShouldEqual("1.5.0");
        Store.AcquiredPackages(Feed, "Test.Pkg").Keys.ShouldContainOnly("3.0.0");
        Store.AcquiredPackages(_other, "Test.Pkg").Keys.ShouldContainOnly("1.5.0");
    }

    [Fact]
    async Task should_reuse_the_same_feeds_cache_offline()
    {
        var first = await Store.Acquire(Feed, "Test.Pkg", "1.0.0");
        File.Delete(Path.Combine(FeedRoot, "Test.Pkg.1.0.0.nupkg"));
        (await Store.Acquire(Feed, "Test.Pkg", "1.0.0")).ShouldEqual(first);
        (await Store.ResolveVersion(Feed, "Test.Pkg", "*")).ShouldEqual("1.0.0");
    }

    [Theory]
    [InlineData("{\"Feed\":\"/some/other/feed\"}")]
    [InlineData("")]
    [InlineData("not json")]
    async Task should_treat_a_marker_for_another_feed_or_without_provenance_as_a_miss(string marker)
    {
        SeedCache(Feed, "Test.Pkg", "1.0.0", marker);
        Store.AcquiredPackages(Feed, "Test.Pkg").ShouldBeEmpty();
        var destination = await Store.Acquire(Feed, "Test.Pkg", "1.0.0");
        (await File.ReadAllTextAsync(Path.Combine(destination, ".cratis-complete"), TestContext.Current.CancellationToken)).ShouldContain(FeedIdentity.Of(Feed).Replace("\\", "\\\\", StringComparison.Ordinal));
        Store.AcquiredPackages(Feed, "Test.Pkg").ContainsKey("1.0.0").ShouldBeTrue();
    }

    [Fact]
    async Task should_keep_explicit_local_installs_separate_from_feed_caches()
    {
        var installed = Store.InstallLocal(Path.Combine(FeedRoot, "Test.Pkg.1.0.0.nupkg"));
        installed.ShouldEqual(Path.Combine(StoreRoot, "local", "Test.Pkg.1.0.0"));
        Store.AcquiredPackages(Feed, "Test.Pkg").ShouldBeEmpty();
        await Store.Acquire(Feed, "Test.Pkg", "1.0.0");
        Directory.Exists(installed).ShouldBeTrue();
    }

    [Theory]
    [InlineData("https://Feed.Example/v3/index.json", "https://feed.example/v3/index.json")]
    [InlineData("https://feed.example:443/v3/index.json/", "https://feed.example/v3/index.json")]
    [InlineData("https://user:secret@feed.example/v3/index.json?token=abc#frag", "https://feed.example/v3/index.json")]
    [InlineData("http://feed.example:8080/nuget/", "http://feed.example:8080/nuget")]
    void should_normalise_remote_feed_identities_without_credentials(string url, string expected) =>
        FeedIdentity.Of(new NuGetFeed("f", url)).ShouldEqual(expected);

    [Theory]
    [InlineData("https://feed.example/v3/index.json", "https://FEED.example:443/v3/index.json/?x=1")]
    [InlineData("https://feed.example/v3/index.json", "https://u:p@feed.example/v3/index.json")]
    void should_scope_equivalent_urls_together(string left, string right) =>
        FeedIdentity.ScopeOf(new NuGetFeed("a", left)).ShouldEqual(FeedIdentity.ScopeOf(new NuGetFeed("b", right)));

    [Fact]
    void should_identify_an_unreadable_remote_address_only_by_a_digest()
    {
        var identity = FeedIdentity.Of(new NuGetFeed("f", "https://someone:hidden@[feed.example/v3"));
        identity.StartsWith("unrecognised:", StringComparison.Ordinal).ShouldBeTrue();
        identity.ShouldNotContain("hidden");
    }

    [Fact]
    void should_scope_different_feeds_apart() =>
        FeedIdentity.ScopeOf(new NuGetFeed("a", "https://feed.example/a")).ShouldNotEqual(FeedIdentity.ScopeOf(new NuGetFeed("a", "https://feed.example/b")));

    [Fact]
    void should_identify_local_feeds_by_full_path()
    {
        var path = Path.Combine(FeedRoot, "sub");
        FeedIdentity.Of(new NuGetFeed("a", path + Path.DirectorySeparatorChar)).ShouldEqual(Path.GetFullPath(path));
    }

    static void PublishDifferent(string root, string id, string version, string name)
    {
        using var stream = File.Create(Path.Combine(root, $"{id}.{version}.nupkg"));
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        using var writer = new StreamWriter(archive.CreateEntry($"{id}/.template.config/template.json").Open());
        writer.Write($"{{ \"name\": \"{name}\", \"shortName\": \"testpkg\" }}");
    }
}
