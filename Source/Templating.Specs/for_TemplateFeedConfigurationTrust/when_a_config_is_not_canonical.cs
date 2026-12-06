// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_TemplateFeedConfigurationTrust;

public class when_a_config_is_not_canonical : Specification
{
    const string TrustedUrl = "https://trusted.example/v3/index.json";
    const string RepositoryUrl = "https://repo.example/v3/index.json";
    const string Add = "<add key='private' value='https://other.example/v3/index.json'/>";
    const string Credential = "<private><add key='Username' value='sample-user'/></private>";
    const string NamespacedClear = "<clear xmlns='urn:example'/>";

    readonly string _variable = $"CRATIS_SPEC_CANONICAL_{Guid.NewGuid():N}";
    string _root = null!;
    string _checkout = null!;
    string _userConfig = null!;
    string _machineConfig = null!;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cratis-config-shape-").FullName;
        _checkout = Directory.CreateDirectory(Path.Combine(_root, "checkout")).FullName;
        _userConfig = Path.Combine(_root, "user.config");
        _machineConfig = Path.Combine(_root, "machine.config");
        Environment.SetEnvironmentVariable(_variable, "sample-token");
        File.WriteAllText(_userConfig,
            $"<configuration><packageSources><add key='private' value='{TrustedUrl}'/></packageSources>" +
            "<packageSourceCredentials><private><add key='Username' value='sample-user'/>" +
            $"<add key='ClearTextPassword' value='%{_variable}%'/></private></packageSourceCredentials></configuration>");
    }

    [Theory]
    [InlineData("<packageSources>" + NamespacedClear + Add + NamespacedClear + "</packageSources>")]
    [InlineData("<disabledPackageSources>" + NamespacedClear + "<add key='other' value='true'/>" + NamespacedClear + "</disabledPackageSources>")]
    [InlineData("<packageSourceCredentials>" + NamespacedClear + Credential + NamespacedClear + "</packageSourceCredentials>")]
    [InlineData("<packageSources><p:clear xmlns:p='urn:example'/></packageSources>")]
    [InlineData("<packageSources xmlns=''><clear/></packageSources>")]
    [InlineData("<packageSources><add xmlns:p='urn:example' key='private' p:value='https://other.example/v3/index.json'/></packageSources>")]
    [InlineData("<packageSources><remove key='private'/></packageSources>")]
    [InlineData("<packageSources><clear/>" + Add + "<clear/></packageSources>")]
    [InlineData("<packageSources>" + Add + "<clear/>" + Add + "</packageSources>")]
    [InlineData("<disabledPackageSources><add key='other'/><add key='OTHER'/></disabledPackageSources>")]
    [InlineData("<disabledPackageSources><add key='other' value='true' protocolVersion='3'/></disabledPackageSources>")]
    [InlineData("<packageSourceCredentials><private><add key='Username' value='sample-user' protocolVersion='3'/></private></packageSourceCredentials>")]
    [InlineData("<packageSourceCredentials>" + Credential + "<_x0070_rivate><add key='Username' value='alias'/></_x0070_rivate></packageSourceCredentials>")]
    [InlineData("<packageSourceCredentials><private><add key='Username' value='one'/><add key='Username' value='two'/></private></packageSourceCredentials>")]
    void should_leave_an_otherwise_authenticated_feed_anonymous_when_a_section_has_an_ambiguous_shape(string section)
    {
        AssertAnonymousUserFeed($"<configuration>{section}</configuration>");
    }

    [Theory]
    [InlineData("<configuration xmlns:p='urn:example'><packageSources/></configuration>")]
    [InlineData("<!DOCTYPE configuration [<!ENTITY marker 'example'>]><configuration/>")]
    [InlineData("<configuration><packageSources>")]
    void should_leave_an_otherwise_authenticated_feed_anonymous_when_the_document_is_not_canonical(string document)
    {
        AssertAnonymousUserFeed(document);
    }

    [Theory]
    [InlineData("config")]
    [InlineData("packageSourceMapping")]
    void should_ignore_nested_sections_when_discovering_authenticated_feeds(string wrapper)
    {
        File.WriteAllText(_machineConfig,
            $"<configuration><{wrapper}><packageSources><add key='other' value='{RepositoryUrl}'/></packageSources>" +
            "<disabledPackageSources><add key='private' value='true'/></disabledPackageSources>" +
            $"<packageSourceCredentials>{Credential}</packageSourceCredentials></{wrapper}></configuration>");

        var feed = NuGetConfig.DiscoverFeeds(_checkout, _userConfig, _machineConfig).Single();

        feed.Url.ShouldEqual(TrustedUrl);
        feed.Password.ShouldEqual("sample-token");
    }

    [Fact]
    void should_ignore_the_shape_of_repository_credentials_when_discovering_anonymous_sources()
    {
        WriteRepositoryConfig(_root, "<packageSourceCredentials>" + NamespacedClear + "</packageSourceCredentials>");
        WriteRepositoryConfig(_checkout, $"<packageSources><add key='repo' value='{RepositoryUrl}'/></packageSources>");

        var feeds = NuGetConfig.DiscoverFeeds(_checkout, _userConfig);

        feeds.Select(feed => feed.Url).ShouldContainOnly(RepositoryUrl, TrustedUrl);
        feeds.ShouldNotContain(feed => feed.Username is not null || feed.Password is not null);
    }

    static void WriteRepositoryConfig(string directory, string section) =>
        File.WriteAllText(Path.Combine(directory, "NuGet.Config"), $"<configuration>{section}</configuration>");

    void AssertAnonymousUserFeed(string document)
    {
        File.WriteAllText(_machineConfig, document);

        var feed = NuGetConfig.DiscoverFeeds(_checkout, _userConfig, _machineConfig).Single();

        feed.Url.ShouldEqual(TrustedUrl);
        feed.Username.ShouldBeNull();
        feed.Password.ShouldBeNull();
    }

    void Destroy()
    {
        Environment.SetEnvironmentVariable(_variable, null);
        Directory.Delete(_root, recursive: true);
    }
}
