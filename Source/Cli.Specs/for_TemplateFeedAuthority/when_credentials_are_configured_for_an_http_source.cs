// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_credentials_are_configured_for_an_http_source : given.a_feed
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => DownloadFrom(HttpOrigin));

    [Fact] void should_refuse_the_source() => _error.ShouldBeOfExactType<TemplatePackageAcquisitionError>();
    [Fact] void should_make_no_request() => RequestCount.ShouldEqual(0);
}
