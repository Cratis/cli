// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_the_version_list_redirects_within_the_configured_origin : given.a_feed
{
    const string Destination = "/redirected-versions/index.json";
    Exception _error;

    void Establish() => Redirect = Destination;

    async Task Because() => _error = await Catch.Exception(() => LatestVersionFrom(FeedAt(FeedOrigin)));

    [Fact] void should_authenticate_the_initial_version_request() => RequestsAt(FeedOrigin, VersionPath).ShouldContainOnly(Authentication.Feed);
    [Fact] void should_refuse_the_redirect() => _error.ShouldBeOfExactType<TemplateFeedRefusedError>();
    [Fact] void should_not_request_the_redirect_destination() => RequestsAt(FeedOrigin, Destination).ShouldBeEmpty();
}
