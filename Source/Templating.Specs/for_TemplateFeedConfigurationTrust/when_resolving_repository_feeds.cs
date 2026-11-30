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
    [InlineData(false)]
    [InlineData(true)]
    void should_not_expand_credentials_when_a_user_config_path_crosses_the_checkout(bool linkLeavesCheckout)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links requires additional privileges on Windows.");
        File.WriteAllText(Path.Combine(_checkout, ".git"), "gitdir: fixture");
        var invocation = Directory.CreateDirectory(Path.Combine(_checkout, "nested", "invocation")).FullName;
        var invocationAlias = Path.Combine(_root, "invocation-link");
        Directory.CreateSymbolicLink(invocationAlias, invocation);
        var inside = Path.Combine(_checkout, ".nuget");
        var outside = Path.Combine(_root, "user");
        var link = linkLeavesCheckout ? inside : outside;
        var target = linkLeavesCheckout ? outside : inside;
        WriteConfig(Path.Combine(target, ConfigName), RepositoryUrl, credential: true);
        Directory.CreateSymbolicLink(link, target);

        var feed = NuGetConfig.DiscoverFeeds(invocationAlias, Path.Combine(link, ConfigName)).Single();

        feed.Url.ShouldEqual(RepositoryUrl);
        feed.Username.ShouldBeNull();
        feed.Password.ShouldBeNull();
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
