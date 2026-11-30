// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_the_service_index_lists_a_different_origin : given.a_feed
{
    string _package;

    void Establish() => ResourceOrigin = OtherOrigin;

    async Task Because() => _package = await DownloadFrom(FeedOrigin);

    [Fact] void should_authenticate_the_service_index_request() => RequestsAt(FeedOrigin).ShouldContainOnly(Authentication.Feed);
    [Fact] void should_request_the_package_without_authentication() => RequestsAt(OtherOrigin).ShouldContainOnly(Authentication.None);
    [Fact] void should_return_the_package() => _package.ShouldEqual(Package);
}
