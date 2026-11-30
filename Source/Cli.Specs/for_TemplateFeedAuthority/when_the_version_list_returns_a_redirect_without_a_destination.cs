// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_the_version_list_returns_a_redirect_without_a_destination : given.a_feed
{
    Exception _error;

    void Establish()
    {
        ResourceOrigin = OtherOrigin;
        ReturnRedirectWithoutDestination = true;
    }

    async Task Because() => _error = await Catch.Exception(() => LatestVersionFrom(FeedAt(FeedOrigin)));

    [Fact] void should_refuse_the_response() => _error.ShouldBeOfExactType<TemplateFeedRefusedError>();
}
