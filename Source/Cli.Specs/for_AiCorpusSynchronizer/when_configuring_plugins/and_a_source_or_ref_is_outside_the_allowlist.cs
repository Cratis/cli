// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_source_or_ref_is_outside_the_allowlist : given.a_corpus_and_a_local_plugin
{
    [Theory]
    [InlineData("ext::invalid", "")]
    [InlineData("http://example.invalid/plugin", "")]
    [InlineData("git://example.invalid/plugin", "")]
    [InlineData("https://example.invalid/plugin with space", "")]
    [InlineData("./../outside", "")]
    [InlineData(".//absolute", "")]
    [InlineData("user@example.invalid:-unexpected", "")]
    [InlineData("-user@example.invalid:plugin", "")]
    [InlineData("file:///not-a-plugin", "-unexpected")]
    [InlineData("file:///not-a-plugin", "with space")]
    [InlineData("file:///not-a-plugin", "-0123456789abcdef0123456789abcdef01234567")]
    [InlineData("./tools/acme", "v1")]
    void should_refuse_the_configuration(string source, string reference)
    {
        var gitRef = reference.Length == 0 ? string.Empty : $",\"ref\":\"{reference}\"";
        WriteConfiguration($$"""[{"name":"acme","source":"{{source}}"{{gitRef}}}]""");

        Catch.Exception(() => Install()).ShouldBeOfExactType<AiMcpConfigurationInvalid>();
    }
}
