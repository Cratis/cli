// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;
using Cratis.Templating.Packages;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_the_source_url_contains_user_information : given.a_feed
{
    [Theory]
    [InlineData("http", "sample-user:sample-key", false)]
    [InlineData("https", "feedhost", false)]
    [InlineData("https", "sample-user:sample-key", true)]
    async Task should_refuse_the_source_without_contacting_it_or_showing_user_information(string scheme, string userInfo, bool hasCredentials)
    {
        var origin = scheme == "http" ? HttpOrigin : OtherOrigin;
        var url = $"{scheme}://{userInfo}@{origin.Authority}/index.json";
        var feed = hasCredentials ? FeedAt(origin) with { Url = url } : new NuGetFeed("test", url);

        var error = await Catch.Exception(() => LatestVersionFrom(feed));

        error.ShouldBeOfExactType<TemplateFeedRefusedError>();
        error.Message.ShouldNotContain(userInfo);
        error.Message.ShouldNotContain(origin.Authority);
        RequestCount.ShouldEqual(0);
    }
}
