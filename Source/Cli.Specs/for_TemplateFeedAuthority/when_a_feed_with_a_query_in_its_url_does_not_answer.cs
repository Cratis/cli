// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;
using Cratis.Templating.Packages;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_a_feed_with_a_query_in_its_url_does_not_answer : given.a_feed
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_the_source_without_its_query(bool hasCredentials)
    {
        var source = new Uri(FeedOrigin, "/missing/index.json");
        var url = $"{source.AbsoluteUri}?key=sample-query-value";
        var feed = hasCredentials ? FeedAt(FeedOrigin) with { Url = url } : new NuGetFeed("test", url);

        var error = await Catch.Exception(() => LatestVersionFrom(feed));

        error.ShouldBeOfExactType<TemplatePackageAcquisitionError>();
        error.Message.ShouldContain(source.AbsoluteUri);
        error.Message.ShouldNotContain("?key=");
        error.Message.ShouldNotContain("sample-query-value");
    }
}
