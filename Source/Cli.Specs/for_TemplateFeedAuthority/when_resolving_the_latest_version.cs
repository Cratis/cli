// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_resolving_the_latest_version : given.a_feed
{
    [Theory]
    [InlineData("feed.example:443", "feed.example", true)]
    [InlineData("FEED.example", "feed.example", true)]
    [InlineData("bücher.example", "xn--bcher-kva.example", true)]
    [InlineData("feed.example", "other.example", false)]
    async Task should_scope_authentication_by_origin(string sourceAuthority, string resourceAuthority, bool sameOrigin)
    {
        ResourceOrigin = new Uri($"https://{resourceAuthority}");
        var feed = FeedAt(FeedOrigin) with { Url = $"https://{sourceAuthority}/index.json" };

        var version = await LatestVersionFrom(feed);

        version.ShouldEqual(Version);
        RequestsAt(FeedOrigin, "/index.json").ShouldContainOnly(Authentication.Feed);
        RequestsAt(FeedOrigin, VersionPath).ShouldContainOnly(sameOrigin ? Authentication.Feed : Authentication.None);
    }
}
