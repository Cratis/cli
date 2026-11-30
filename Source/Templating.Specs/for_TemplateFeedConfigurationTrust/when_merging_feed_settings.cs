// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml.Linq;
using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_TemplateFeedConfigurationTrust;

public class when_merging_feed_settings : Specification
{
    const string TrustedUrl = "https://trusted.example/v3/index.json";
    const string RepositoryUrl = "https://repo.example/v3/index.json";
    const string LowerPriorityRepositoryUrl = "https://less-preferred.example/v3/index.json";
    const string Private = "private";

    string _root = null!;
    string _checkout = null!;
    string _userConfig = null!;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cratis-feed-precedence-").FullName;
        _checkout = Directory.CreateDirectory(Path.Combine(_root, "checkout")).FullName;
        _userConfig = Path.Combine(_root, "user.config");
        WriteConfig(_userConfig,
            Sources(Add(Private, TrustedUrl)),
            new XElement("packageSourceCredentials", new XElement(Private, Add("Username", "sample-user"), Add("ClearTextPassword", "sample-token"))));
    }

    [Theory]
    [InlineData("repository clears inherited sources")]
    [InlineData("add and disable then clear the source section")]
    [InlineData("repository false entry leaves an inherited source disabled")]
    [InlineData("last disable wins across multiple sections")]
    [InlineData("malformed repository configuration")]
    [InlineData("repository override has no source URL")]
    void should_not_offer_an_inherited_source_when_the_effective_configuration_excludes_it(string scenario)
    {
        var path = Path.Combine(_checkout, "NuGet.Config");
        switch (scenario)
        {
            case "repository clears inherited sources":
                WriteConfig(path, Sources(new XElement("clear")));
                break;
            case "add and disable then clear the source section":
                WriteConfig(path, Sources(Add(Private, RepositoryUrl), new XElement("clear")), Disabled(Add(Private, "true")));
                break;
            case "repository false entry leaves an inherited source disabled":
                DisableTrustedSource();
                WriteConfig(path, Disabled(Add(Private, "false")));
                break;
            case "last disable wins across multiple sections":
                WriteConfig(path, Disabled(Add(Private, "false")), Disabled(new XElement("clear"), Add(Private, "TRUE")));
                break;
            case "repository override has no source URL":
                WriteConfig(path, Sources(new XElement("add", new XAttribute("key", Private))));
                break;
            case "malformed repository configuration":
                File.WriteAllText(path, "<configuration><packageSources><clear/>");
                break;
        }

        NuGetConfig.DiscoverFeeds(_checkout, _userConfig).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("other")]
    [InlineData(null)]
    void should_not_offer_a_source_with_a_disabled_key_regardless_of_its_value(string? value)
    {
        var entry = new XElement("add", new XAttribute("key", Private));
        if (value is not null)
        {
            entry.SetAttributeValue("value", value);
        }
        WriteConfig(Path.Combine(_checkout, "NuGet.Config"), Disabled(entry));

        NuGetConfig.DiscoverFeeds(_checkout, _userConfig).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("packageSources")]
    [InlineData("disabledPackageSources")]
    [InlineData("packageSourceCredentials")]
    void should_not_offer_feeds_when_an_entry_is_between_duplicate_clears(string section)
    {
        var entry = section switch
        {
            "packageSources" => Add(Private, RepositoryUrl),
            "disabledPackageSources" => Add(Private, "false"),
            _ => new XElement(Private, Add("ClearTextPassword", "repository-token"))
        };
        WriteConfig(Path.Combine(_checkout, "NuGet.Config"),
            new XElement(section, new XElement("clear"), entry, new XElement("clear")));

        NuGetConfig.DiscoverFeeds(_checkout, _userConfig).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("repository adds a source after clear", Private, RepositoryUrl, false)]
    [InlineData("a disabled higher priority alias does not reserve the URL", Private, TrustedUrl, true)]
    [InlineData("repository disables inherited source and adds an enabled alias", "mirror", TrustedUrl, false)]
    [InlineData("repository clears the inherited disabled state", Private, TrustedUrl, true)]
    void should_select_an_enabled_source_with_only_its_own_credentials(string scenario, string name, string url, bool authenticated)
    {
        var path = Path.Combine(_checkout, "NuGet.Config");
        switch (scenario)
        {
            case "repository adds a source after clear":
                WriteConfig(path, Sources(Add("discarded", TrustedUrl), new XElement("clear"), Add(Private, RepositoryUrl)));
                break;
            case "a disabled higher priority alias does not reserve the URL":
                WriteConfig(path, Sources(Add("disabled-alias", TrustedUrl)), Disabled(Add("disabled-alias", "true")));
                break;
            case "repository disables inherited source and adds an enabled alias":
                WriteConfig(path, Disabled(Add(Private, "true")), Sources(Add("mirror", TrustedUrl)));
                break;
            case "repository clears the inherited disabled state":
                DisableTrustedSource();
                WriteConfig(path, Disabled(Add(Private, "true"), new XElement("clear")));
                break;
        }

        var feed = NuGetConfig.DiscoverFeeds(_checkout, _userConfig).Single();

        feed.Name.ShouldEqual(name);
        feed.Url.ShouldEqual(url);
        feed.Password.ShouldEqual(authenticated ? "sample-token" : null);
    }

    [Theory]
    [InlineData("nuget.config", null)]
    [InlineData("NuGet.config", null)]
    [InlineData("NuGet.Config", null)]
    [InlineData("nuget.config", "NuGet.config")]
    [InlineData("NuGet.config", "NuGet.Config")]
    void should_use_only_the_first_matching_config_name_in_each_directory(string preferred, string? lowerPriority)
    {
        if (lowerPriority is not null)
        {
            WriteConfig(Path.Combine(_checkout, lowerPriority), Sources(Add("other", LowerPriorityRepositoryUrl)));
            Assert.SkipWhen(File.Exists(Path.Combine(_checkout, preferred)), "Distinct config spellings require a case-sensitive filesystem.");
        }

        WriteConfig(Path.Combine(_checkout, preferred), Sources(Add(Private, RepositoryUrl)));

        var feed = NuGetConfig.DiscoverFeeds(_checkout, _userConfig).Single();

        feed.Url.ShouldEqual(RepositoryUrl);
        feed.Password.ShouldBeNull();
    }

    static XElement Add(string key, string value) => new("add", new XAttribute("key", key), new XAttribute("value", value));

    static XElement Sources(params XElement[] elements) => new("packageSources", elements);

    static XElement Disabled(params XElement[] elements) => new("disabledPackageSources", elements);

    static void WriteConfig(string path, params XElement[] elements) => new XElement("configuration", elements).Save(path);

    void DisableTrustedSource()
    {
        var config = XElement.Load(_userConfig);
        config.Add(Disabled(Add(Private, "true")));
        config.Save(_userConfig);
    }

    void Destroy() => Directory.Delete(_root, recursive: true);
}
