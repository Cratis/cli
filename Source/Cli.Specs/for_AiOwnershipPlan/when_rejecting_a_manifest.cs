// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiOwnershipPlan;

public class when_rejecting_a_manifest
{
    [Theory]
    [InlineData("3.182.0+writer", "3.179.4+reader", "3.182.0", "3.179.4")]
    [InlineData("3.182.0", "3.182.0-rc.1", "3.182.0", "3.182.0-rc.1")]
    void should_suggest_upgrading_for_a_newer_writer(string writer, string running, string displayedWriter, string displayedRunning)
    {
        var error = RejectManifest(writer, running);

        error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        error!.Message.ShouldContain("cratis update");
        error.Message.ShouldContain(displayedWriter);
        error.Message.ShouldContain(displayedRunning);
        error.Message.ShouldNotContain("+");
    }

    [Theory]
    [InlineData("3.179.4+writer", "3.179.4+reader")]
    [InlineData("3.179.4-rc.1", "3.179.4")]
    [InlineData(null, "3.179.4")]
    [InlineData("unknown", "3.179.4")]
    [InlineData("3.182.0", "1.0.0")]
    [InlineData("3.182.0", "0.0.0")]
    [InlineData("3.182.0", "unknown")]
    void should_keep_the_ownership_error_when_the_writer_is_not_known_to_be_newer(string? writer, string running)
    {
        var error = RejectManifest(writer, running);

        error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        error!.Message.ShouldContain("integration: \".codex/new-integration.json\"");
    }

    static Exception? RejectManifest(string? writer, string running)
    {
        var manifest = new AiInstallationManifest("test", [], [new(".codex/new-integration.json", "../.cratis/ai/harnesses/codex/new-integration.json", false)])
        {
            WrittenByCli = writer
        };
        var selection = new AiOwnershipSelection(manifest, [], []) { RunningCliVersion = running };
        return Catch.Exception(() => AiOwnershipPlan.Create(new DirectoryInfo("."), selection, new(false)));
    }
}
