// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.Packages;

namespace Cratis.Templating.Specs.for_NuGetConfig.when_discovering_feeds;

public class and_the_config_carries_base64_credentials : given_a_configuration_directory
{
    void Because()
    {
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("secret"));
        var userConfig = WriteConfig("user/NuGet.Config", $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<configuration>\n  <packageSources>\n    <add key=\"private\" value=\"https://private.example/v3/index.json\" />\n  </packageSources>\n  <packageSourceCredentials>\n    <private>\n      <add key=\"Username\" value=\"user\" />\n      <add key=\"Password\" value=\"{encoded}\" />\n    </private>\n  </packageSourceCredentials>\n</configuration>");
        var checkout = Directory.CreateDirectory(Path.Combine(ConfigRoot, "checkout"));
        Feeds = NuGetConfig.DiscoverFeeds(checkout.FullName, userConfig);
    }

    [Fact] void should_decode_the_base64_password() => Feeds[0].Password.ShouldEqual("secret");
}
