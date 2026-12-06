// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml;
using System.Xml.Linq;
using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_TemplateFeedConfigurationTrust;

public class when_resolving_repository_feeds : Specification
{
    const string ConfigName = "NuGet.Config";
    const string TrustedUrl = "https://trusted.example/v3/index.json";
    const string RepositoryUrl = "https://repo.example/v3/index.json";
    const string Version = "1.0.0";

    readonly string _variable = $"CRATIS_SPEC_TOKEN_{Guid.NewGuid():N}";
    string _root = null!;
    string _checkout = null!;
    string _userConfig = null!;
    string _machineConfig = null!;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cratis-feed-configuration-").FullName;
        _checkout = Directory.CreateDirectory(Path.Combine(_root, "checkout")).FullName;
        _userConfig = Path.Combine(_root, "user", ConfigName);
        _machineConfig = Path.Combine(_root, "machine", ConfigName);
        Environment.SetEnvironmentVariable(_variable, "sample-value");
    }

    [Theory]
    [InlineData("repository defines source and credentials", RepositoryUrl)]
    [InlineData("repository overrides the source key", RepositoryUrl)]
    [InlineData("repository overrides the source URL under another key", "https://trusted.example:443/v3/index.json")]
    [InlineData("repository overrides the URL with a fragment", "https://TRUSTED.example/v3/index.json#fragment")]
    [InlineData("repository overrides only the credential", TrustedUrl)]
    [InlineData("repository overrides an encoded credential name", TrustedUrl)]
    [InlineData("user and machine configuration split source and credentials", TrustedUrl)]
    [InlineData("user configuration is inside the invocation tree", RepositoryUrl)]
    async Task should_resolve_the_effective_feed_anonymously(string scenario, string expectedUrl)
    {
        var repositoryConfig = Path.Combine(_checkout, ConfigName);
        var userConfig = _userConfig;
        switch (scenario)
        {
            case "repository defines source and credentials":
                WriteConfig(repositoryConfig, RepositoryUrl, credential: true);
                break;
            case "repository overrides the source key":
                WriteConfig(repositoryConfig, RepositoryUrl);
                WriteConfig(_userConfig, TrustedUrl, credential: true);
                break;
            case "repository overrides the source URL under another key":
            case "repository overrides the URL with a fragment":
                WriteConfig(repositoryConfig, expectedUrl, name: "mirror");
                WriteConfig(_userConfig, TrustedUrl, credential: true);
                break;
            case "repository overrides only the credential":
                WriteConfig(repositoryConfig, credential: true);
                WriteConfig(_userConfig, TrustedUrl, credential: true);
                break;
            case "repository overrides an encoded credential name":
                WriteConfig(repositoryConfig, credential: true, name: "private feed");
                WriteConfig(_userConfig, TrustedUrl, credential: true, name: "private feed");
                break;
            case "user and machine configuration split source and credentials":
                WriteConfig(_userConfig, credential: true);
                WriteConfig(_machineConfig, TrustedUrl);
                break;
            case "user configuration is inside the invocation tree":
                userConfig = Path.Combine(_checkout, ".nuget", ConfigName);
                WriteConfig(userConfig, RepositoryUrl, credential: true);
                break;
        }

        var feed = NuGetConfig.DiscoverFeeds(_checkout, userConfig, _machineConfig).Single();
        feed.Url.ShouldEqual(expectedUrl);
        feed.Username.ShouldBeNull();
        feed.Password.ShouldBeNull();

        await AssertAnonymousRequests(feed, expectedUrl);
    }

    static async Task AssertAnonymousRequests(NuGetFeed feed, string expectedUrl)
    {
        using var handler = new FakeHttpHandler();
        handler.Respond(new Uri(expectedUrl).ToString(), () => """{"resources":[{"@type":"PackageBaseAddress/3.0.0","@id":"https://flat.example"}]}""");
        handler.ServeVersions("test.pkg", Version);
        using var transport = new HttpClient(handler);
        var version = await new NuGetClient(transport).GetLatestVersion(feed, "Test.Pkg").WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        version.ShouldEqual(Version);
        handler.Requests.Count.ShouldEqual(2);
        handler.Requests.ShouldNotContain(request => request.Headers.Authorization is not null);
    }

    [Theory]
    [InlineData(false, "nuget.config")]
    [InlineData(true, "NuGet.Config")]
    [InlineData(false, "NUGET.CONFIG")]
    async Task should_not_authenticate_a_trusted_feed_when_an_ancestor_has_a_config(bool aboveCheckout, string configName)
    {
        Directory.CreateDirectory(Path.Combine(_checkout, ".git"));
        var invocation = Directory.CreateDirectory(Path.Combine(_checkout, "src")).FullName;
        WriteConfig(Path.Combine(aboveCheckout ? _root : _checkout, configName), RepositoryUrl, credential: true, name: "repository");

        await AssertTrustedFeedIsAnonymous(invocation);
    }

    [Fact]
    async Task should_not_authenticate_a_trusted_feed_when_an_ancestor_has_a_dangling_config_link()
    {
        CreateLink(() => File.CreateSymbolicLink(Path.Combine(_checkout, "nuget.config"), Path.Combine(_root, "missing.config")));

        await AssertTrustedFeedIsAnonymous(_checkout);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_not_authenticate_a_trusted_feed_when_either_invocation_chain_has_a_config(bool physicalAncestor)
    {
        var target = Directory.CreateDirectory(Path.Combine(_checkout, "nested")).FullName;
        var logicalAncestor = Directory.CreateDirectory(Path.Combine(_root, "logical")).FullName;
        var invocation = Path.Combine(logicalAncestor, "invocation");
        CreateLink(() => Directory.CreateSymbolicLink(invocation, target));
        WriteConfig(Path.Combine(physicalAncestor ? _checkout : logicalAncestor, ConfigName), RepositoryUrl, credential: true, name: "repository");

        await AssertTrustedFeedIsAnonymous(invocation);
    }

    [Fact]
    async Task should_not_authenticate_when_the_shells_logical_working_directory_has_a_config()
    {
        var logicalAncestor = Directory.CreateDirectory(Path.Combine(_root, "logical")).FullName;
        var logical = Path.Combine(logicalAncestor, "invocation");
        CreateLink(() => Directory.CreateSymbolicLink(logical, _checkout));
        WriteConfig(Path.Combine(logicalAncestor, ConfigName), RepositoryUrl, credential: true, name: "repository");

        await AssertTrustedFeedIsAnonymous(_checkout, logical);
    }

    [Fact]
    async Task should_not_authenticate_a_trusted_feed_when_the_invocation_cannot_be_resolved() =>
        await AssertTrustedFeedIsAnonymous(Path.Combine(_checkout, "missing"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_not_expand_credentials_when_a_user_config_path_crosses_the_checkout(bool linkLeavesCheckout)
    {
        File.WriteAllText(Path.Combine(_checkout, ".git"), "gitdir: fixture");
        var invocation = Directory.CreateDirectory(Path.Combine(_checkout, "nested", "invocation")).FullName;
        var invocationAlias = Path.Combine(_root, "invocation-link");
        CreateLink(() => Directory.CreateSymbolicLink(invocationAlias, invocation));
        var inside = Path.Combine(_checkout, ".nuget");
        var outside = Path.Combine(_root, "user");
        var link = linkLeavesCheckout ? inside : outside;
        var target = linkLeavesCheckout ? outside : inside;
        WriteConfig(Path.Combine(target, ConfigName), RepositoryUrl, credential: true);
        CreateLink(() => Directory.CreateSymbolicLink(link, target));

        var feed = NuGetConfig.DiscoverFeeds(invocationAlias, Path.Combine(link, ConfigName)).Single();

        feed.Url.ShouldEqual(RepositoryUrl);
        feed.Username.ShouldBeNull();
        feed.Password.ShouldBeNull();
    }

    [Fact]
    async Task should_not_authenticate_when_a_user_config_is_inside_the_resolved_checkout_root()
    {
        Directory.CreateDirectory(Path.Combine(_checkout, ".git"));
        var alias = Path.Combine(_root, "checkout-link");
        var work = Path.Combine(_checkout, "work");
        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        CreateLink(() => Directory.CreateSymbolicLink(alias, _checkout));
        CreateLink(() => Directory.CreateSymbolicLink(work, outside));
        var userConfig = Path.Combine(_checkout, ".nuget", ConfigName);
        WriteConfig(userConfig, TrustedUrl, credential: true);

        var feed = NuGetConfig.DiscoverFeeds(Path.Combine(alias, "work"), userConfig).Single();

        await AssertAnonymousRequests(feed, TrustedUrl);
    }

    [Fact]
    async Task should_not_authenticate_when_the_machine_config_path_is_not_a_file()
    {
        Directory.CreateDirectory(_machineConfig);
        WriteConfig(_userConfig, TrustedUrl, credential: true);

        var feed = NuGetConfig.DiscoverFeeds(_checkout, _userConfig, _machineConfig).Single();

        await AssertAnonymousRequests(feed, TrustedUrl);
    }

    [Theory]
    [InlineData(".git")]
    [InlineData(".hg")]
    [InlineData(".jj")]
    [InlineData(".svn")]
    void should_ignore_credentials_for_a_case_variant_of_the_checkout(string marker)
    {
        var caseVariant = Path.Combine(_root, "CHECKOUT");
        Assert.SkipUnless(Directory.Exists(caseVariant), "This scenario requires a case-insensitive filesystem.");
        Directory.CreateDirectory(Path.Combine(_checkout, marker));
        var invocation = Directory.CreateDirectory(Path.Combine(_checkout, "src")).FullName;
        var userConfig = Path.Combine(caseVariant, ".nuget", ConfigName);
        WriteConfig(userConfig, RepositoryUrl, credential: true);

        var feed = NuGetConfig.DiscoverFeeds(invocation, userConfig).Single();

        feed.Url.ShouldEqual(RepositoryUrl);
        feed.Username.ShouldBeNull();
        feed.Password.ShouldBeNull();
    }

    [Fact]
    void should_not_use_a_relative_user_config_path()
    {
        WriteConfig(_userConfig, TrustedUrl, credential: true);
        var relativeUserConfig = Path.GetRelativePath(Environment.CurrentDirectory, _userConfig);
        var defaultFeeds = NuGetConfig.DiscoverFeeds(_checkout, _machineConfig);

        NuGetConfig.DiscoverFeeds(_checkout, relativeUserConfig).SequenceEqual(defaultFeeds).ShouldBeTrue();
    }

    [Fact]
    async Task should_refuse_credentials_for_http_without_expanding_the_token()
    {
        WriteConfig(_userConfig, "http://trusted.example/v3/index.json", credential: true);
        using var handler = new FakeHttpHandler();
        using var transport = new HttpClient(handler);

        var feed = NuGetConfig.DiscoverFeeds(_checkout, _userConfig).Single();
        var error = await Catch.Exception(() => new NuGetClient(transport).GetLatestVersion(feed, "Test.Pkg")
            .WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken));

        feed.Password.ShouldEqual($"%{_variable}%");
        error.ShouldBeOfExactType<TemplateFeedRefusedError>();
        handler.Requests.ShouldBeEmpty();
    }

    async Task AssertTrustedFeedIsAnonymous(string invocation, string? shellWorkingDirectory = null)
    {
        WriteConfig(_userConfig, TrustedUrl, credential: true);
        var feed = NuGetConfig.DiscoverFeeds(invocation, _userConfig, shellWorkingDirectory: shellWorkingDirectory).Single(feed => feed.Url == TrustedUrl);

        await AssertAnonymousRequests(feed, TrustedUrl);
    }

    static void CreateLink(Action create)
    {
        try
        {
            create();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Assert.Skip("Creating symbolic links is not permitted on this filesystem.");
        }
    }

    void WriteConfig(string path, string? url = null, bool credential = false, string name = "private")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        new XElement("configuration",
            url is not null ? new XElement("packageSources", Entry(name, url)) : null,
            credential ? new XElement("packageSourceCredentials",
                new XElement(XmlConvert.EncodeLocalName(name), Entry("Username", "sample-user"), Entry("ClearTextPassword", $"%{_variable}%"))) : null).Save(path);
    }

    static XElement Entry(string key, string value) => new("add", new XAttribute("key", key), new XAttribute("value", value));

    void Destroy()
    {
        Environment.SetEnvironmentVariable(_variable, null);
        Directory.Delete(_root, recursive: true);
    }
}
