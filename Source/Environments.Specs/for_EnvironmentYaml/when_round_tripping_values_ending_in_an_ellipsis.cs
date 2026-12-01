// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_EnvironmentYaml;

public class when_round_tripping_values_ending_in_an_ellipsis : Specification
{
    public static TheoryData<ConfigEntryKind, string> Cases => new()
    {
        { ConfigEntryKind.Plain, "wait..." },
        { ConfigEntryKind.Plain, "..." },
        { ConfigEntryKind.Plain, "a...b" },
        { ConfigEntryKind.Plain, "wait...\n..." },
        { ConfigEntryKind.Plain, "x\n...\ny" },
        { ConfigEntryKind.Reference, "cratis/prod/wait..." },
        { ConfigEntryKind.Secure, "AAEC..." }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    void should_keep_the_value_and_the_following_keys(ConfigEntryKind kind, string value)
    {
        var document = new EnvironmentDocument();
        document.Config["first"] = new ConfigEntry(kind, value);
        document.Config["second"] = ConfigEntry.Plain("next");
        var result = EnvironmentYaml.Parse(EnvironmentYaml.Write(document));

        result.Config["first"].ShouldEqual(new ConfigEntry(kind, value));
        result.Config["second"].ShouldEqual(ConfigEntry.Plain("next"));
    }

    [Fact]
    void should_keep_a_trailing_ellipsis_value_on_the_last_entry()
    {
        var document = new EnvironmentDocument();
        document.Config["last"] = ConfigEntry.Plain("wait...");
        var yaml = EnvironmentYaml.Write(document);

        EnvironmentYaml.Parse(yaml).Config["last"].Value.ShouldEqual("wait...");
        yaml.EndsWith("wait..." + Environment.NewLine, StringComparison.Ordinal).ShouldBeTrue();
    }

    [Fact]
    void should_write_ordinary_documents_unchanged()
    {
        var document = new EnvironmentDocument();
        document.Config["a"] = ConfigEntry.Plain("b");

        EnvironmentYaml.Write(document).ShouldEqual(
            string.Join(Environment.NewLine, "secretsProvider: passphrase", "config:", "  a: b") + Environment.NewLine);
    }
}
