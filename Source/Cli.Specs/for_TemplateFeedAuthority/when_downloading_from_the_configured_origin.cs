// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_downloading_from_the_configured_origin : given.a_feed
{
    string _package;

    async Task Because() => _package = await DownloadFrom(FeedOrigin);

    [Fact] void should_authenticate_the_service_index_and_package_requests() => RequestsAt(FeedOrigin).ShouldContainOnly(Authentication.Feed, Authentication.Feed);
    [Fact] void should_return_the_package() => _package.ShouldEqual(Package);
}
