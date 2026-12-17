// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_source_has_credentials_or_an_option_like_host : Specification
{
    [Theory]
    [InlineData("https://sentinel@example.invalid/repo")]
    [InlineData("https://user:sentinel@example.invalid/repo")]
    [InlineData("ssh://user:sentinel@example.invalid/repo")]
    [InlineData("ssh://-oProxyCommand=sentinel/repo")]
    void should_refuse_the_source_without_disclosing_it(string source)
    {
        var error = Catch.Exception(() => AiPluginReference.Validate([new("acme", source)]));

        error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        error!.Message.ShouldNotContain("sentinel");
    }
}
