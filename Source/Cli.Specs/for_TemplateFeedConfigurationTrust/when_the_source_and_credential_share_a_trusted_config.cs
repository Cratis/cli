// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml;
using System.Xml.Linq;
using Cratis.Cli.for_TemplateFeedAuthority.given;
using Cratis.Templating.Packages;

namespace Cratis.Cli.for_TemplateFeedConfigurationTrust;

public class when_the_source_and_credential_share_a_trusted_config : a_feed
{
    readonly string _variable = $"CRATIS_SPEC_TOKEN_{Guid.NewGuid():N}";
    string _root;
    string _checkout;
    string _config;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cratis-trusted-feed-").FullName;
        _checkout = Directory.CreateDirectory(Path.Combine(_root, "checkout")).FullName;
        var user = Directory.CreateDirectory(Path.Combine(_root, "checkout-user")).FullName;
        _config = Path.Combine(user, "NuGet.Config");
        var fixture = FeedAt(FeedOrigin) with { Name = "private feed" };
        Environment.SetEnvironmentVariable(_variable, fixture.Password);
        var source = Entry(fixture.Name, fixture.Url);
        source.SetAttributeValue("protocolVersion", "3");
        source.SetAttributeValue("minPublishAgeHours", "12");
        source.SetAttributeValue("allowInsecureConnections", "false");
        source.SetAttributeValue("disableTLSCertificateValidation", "false");
        new XElement("configuration",
            new XElement("packageSources", source),
            new XElement("packageSourceCredentials",
                new XElement(XmlConvert.EncodeLocalName(fixture.Name),
                    Entry("Username", fixture.Username!),
                    Entry("ClearTextPassword", $"%{_variable}%"),
                    Entry("ValidAuthenticationTypes", "basic"))))
            .Save(_config);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    async Task should_authenticate_only_requests_to_the_configured_https_origin(bool sameOrigin, bool machineConfig)
    {
        ResourceOrigin = sameOrigin ? FeedOrigin : OtherOrigin;
        var missingUserConfig = Path.Combine(_root, "missing", "NuGet.Config");
        var feed = (machineConfig
            ? NuGetConfig.DiscoverFeeds(_checkout, missingUserConfig, _config)
            : NuGetConfig.DiscoverFeeds(_checkout, _config)).Single();

        var version = await LatestVersionFrom(feed);

        version.ShouldEqual(Version);
        RequestsAt(FeedOrigin, "/index.json").ShouldContainOnly(Authentication.Feed);
        RequestsAt(ResourceOrigin, VersionPath).ShouldContainOnly(sameOrigin ? Authentication.Feed : Authentication.None);
        RequestCount.ShouldEqual(2);
    }

    [Fact]
    async Task should_use_the_feed_without_authentication_when_the_credential_shape_is_unsupported()
    {
        var path = Path.Combine(Path.GetDirectoryName(_config)!, "unsupported.config");
        var config = XElement.Load(_config);
        config.Element("packageSourceCredentials")!.Elements().Single().Add(Entry("UnsupportedCredentialSetting", "example"));
        config.Save(path);

        var feed = NuGetConfig.DiscoverFeeds(_checkout, path).Single();
        var version = await LatestVersionFrom(feed);

        version.ShouldEqual(Version);
        RequestsAt(FeedOrigin, "/index.json").ShouldContainOnly(Authentication.None);
        RequestsAt(FeedOrigin, VersionPath).ShouldContainOnly(Authentication.None);
        RequestCount.ShouldEqual(2);
    }

    [Theory]
    [InlineData("packageSources")]
    [InlineData("disabledPackageSources")]
    [InlineData("packageSourceCredentials")]
    [InlineData("packageSourceMapping")]
    [InlineData("config")]
    async Task should_authenticate_only_the_configured_feed_when_its_name_matches_a_section(string name)
    {
        var path = Path.Combine(Path.GetDirectoryName(_config)!, $"{name}.config");
        var config = XElement.Load(_config);
        config.Element("packageSources")!.Elements().Single().SetAttributeValue("key", name);
        config.Element("packageSourceCredentials")!.Elements().Single().Name = name;
        config.Save(path);

        var feed = NuGetConfig.DiscoverFeeds(_checkout, path).Single();
        feed.Name.ShouldEqual(name);
        feed.Url.ShouldEqual(FeedAt(FeedOrigin).Url);

        var version = await LatestVersionFrom(feed);

        version.ShouldEqual(Version);
        RequestsAt(FeedOrigin, "/index.json").ShouldContainOnly(Authentication.Feed);
        RequestsAt(FeedOrigin, VersionPath).ShouldContainOnly(Authentication.Feed);
        RequestCount.ShouldEqual(2);
    }

    static XElement Entry(string key, string value) => new("add", new XAttribute("key", key), new XAttribute("value", value));

    void Destroy()
    {
        Environment.SetEnvironmentVariable(_variable, null);
        Directory.Delete(_root, recursive: true);
    }
}
