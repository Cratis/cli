// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_an_authenticated_request_redirects_to_a_different_origin : given.a_feed
{
    Exception _error;

    void Establish() => Redirect = new Uri(OtherOrigin, PackagePath).AbsoluteUri;

    async Task Because() => _error = await Catch.Exception(() => DownloadFrom(FeedOrigin));

    [Fact] void should_authenticate_the_initial_package_request() => RequestsAt(FeedOrigin).ShouldContainOnly(Authentication.Feed, Authentication.Feed);
    [Fact] void should_refuse_the_redirect() => _error.ShouldBeOfExactType<TemplateFeedRefusedError>();
    [Fact] void should_not_contact_the_redirect_destination() => RequestsAt(OtherOrigin).ShouldBeEmpty();
}
