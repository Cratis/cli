// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_TemplateFeedConfigurationTrust;

public class when_credentials_are_ignored : Specification
{
    const string Url = "https://feed.example/v3/index.json";
    const string WithCredentials =
        $"<configuration><packageSources><add key='private' value='{Url}'/></packageSources>" +
        "<packageSourceCredentials><private><add key='Username' value='u'/><add key='ClearTextPassword' value='%TOKEN%'/></private></packageSourceCredentials></configuration>";
    const string WithoutCredentials = $"<configuration><packageSources><add key='private' value='{Url}'/></packageSources></configuration>";

    string _root = null!;
    string _checkout = null!;
    string _userConfig = null!;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cratis-config-warning-").FullName;
        _checkout = Directory.CreateDirectory(Path.Combine(_root, "checkout")).FullName;
        _userConfig = Path.Combine(_root, "user", "NuGet.Config");
        Directory.CreateDirectory(Path.GetDirectoryName(_userConfig)!);
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, null, 1)]
    [InlineData(false, false, 0)]
    [InlineData(null, null, 0)]
    void should_warn_once_only_when_a_config_has_credentials(bool? repositoryCredentials, bool? userCredentials, int expectedWarnings)
    {
        if (repositoryCredentials is { } repository)
        {
            File.WriteAllText(Path.Combine(_checkout, "nuget.config"), repository ? WithCredentials : WithoutCredentials);
        }
        if (userCredentials is { } user)
        {
            File.WriteAllText(_userConfig, user ? WithCredentials : WithoutCredentials);
        }
        List<string> warnings = [];
        var warning = new CredentialWarning(warnings.Add);

        var first = NuGetConfig.DiscoverFeeds(_checkout, _userConfig, warning: warning);
        NuGetConfig.DiscoverFeeds(_checkout, _userConfig, warning: warning);

        warnings.Count.ShouldEqual(expectedWarnings);
        first.ShouldNotContain(feed => feed.Username is not null || feed.Password is not null);
    }

    [Fact]
    void should_warn_when_only_the_user_config_has_credentials_and_a_repository_config_exists()
    {
        File.WriteAllText(Path.Combine(_checkout, "nuget.config"), WithoutCredentials);
        File.WriteAllText(_userConfig, WithCredentials);
        List<string> warnings = [];

        NuGetConfig.DiscoverFeeds(_checkout, _userConfig, warning: new CredentialWarning(warnings.Add));

        warnings.Count.ShouldEqual(1);
    }

    [Fact]
    void should_prefer_the_application_data_config_on_windows_and_keep_the_profile_config_as_fallback()
    {
        var paths = NuGetConfig.UserConfigPaths(isWindows: true, "app", "profile");

        paths.ShouldContainOnly(Path.Combine("app", "NuGet", "NuGet.Config"), Path.Combine("profile", ".nuget", "NuGet", "NuGet.Config"));
    }

    [Fact]
    void should_use_only_the_profile_config_elsewhere()
    {
        var paths = NuGetConfig.UserConfigPaths(isWindows: false, "app", "profile");

        paths.ShouldContainOnly(Path.Combine("profile", ".nuget", "NuGet", "NuGet.Config"));
    }

    void Destroy() => Directory.Delete(_root, recursive: true);
}
