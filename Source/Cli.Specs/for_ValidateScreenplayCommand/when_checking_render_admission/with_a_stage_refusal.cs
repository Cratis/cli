// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_checking_render_admission;

public class with_a_stage_refusal : given.a_stage_refused_model
{
    async Task Because() => await Run("--executable", "--target", "cratis", "--name", "Projects");

    [Fact] void should_fail_validation() => _exitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_report_the_stage_refusal() => _error.ShouldContain("STAGE-ESM-053");
    [Fact] void should_report_the_play_location() => Diagnostic.GetProperty("location").GetString().ShouldContain("MyApp.play(");
    [Fact] void should_keep_the_semantic_identity() => Diagnostic.GetProperty("subject").GetString().StartsWith("sem1:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact]
    void should_report_binding_separately_from_admission()
    {
        using var document = JsonDocument.Parse(_output);
        document.RootElement.GetProperty("binding").GetProperty("executable").GetBoolean().ShouldBeTrue();
        document.RootElement.GetProperty("targetAdmission").GetProperty("status").GetString().ShouldEqual("failed");
    }
    [Fact]
    void should_name_the_full_count_beside_the_numeric_diagnostics_and_keep_the_stage_diagnostics_on_stderr()
    {
        using var document = JsonDocument.Parse(_output);
        var count = document.RootElement.GetProperty("diagnosticCount").GetInt32();
        (count > 0).ShouldBeTrue();
        document.RootElement.GetProperty("diagnostics").GetInt32().ShouldEqual(count);
        Diagnostic.GetProperty("code").GetString().ShouldEqual("STAGE-ESM-053");
    }
    [Fact] void should_write_nothing() => Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(_document)).Count().ShouldEqual(1);

    JsonElement Diagnostic
    {
        get
        {
            using var document = JsonDocument.Parse(_error.Split('\n')[0]);
            return document.RootElement.GetProperty("diagnostics").EnumerateArray()
                .First(diagnostic => diagnostic.GetProperty("code").GetString() == "STAGE-ESM-053").Clone();
        }
    }
}
