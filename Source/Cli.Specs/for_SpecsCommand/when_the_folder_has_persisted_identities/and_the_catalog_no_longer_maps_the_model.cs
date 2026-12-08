// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_the_folder_has_persisted_identities;

/// <summary>
/// Refusing is the specified behavior, and it is deliberately the refusal export gives rather than a run with
/// derived identities: the only derived folder read available goes through the Screenplay MCP's open-workspace,
/// which refuses this same folder with IdentityMappingConflict, so there is no tolerant read to fall back to. Both
/// commands are run here so the pair stays specified together - if either stopped refusing, this would fail.
/// </summary>
public class and_the_catalog_no_longer_maps_the_model : given.a_model_with_specifications
{
    CommandOutcome _specs;
    CommandOutcome _export;
    Exception _derivedRead;

    void Establish()
    {
        PersistIdentities();
        File.Move(_modelFile, Path.Combine(_root, "renamed.play"));
    }

    async Task Because()
    {
        _specs = await Run("specs");
        _export = await Run("screenplay", "export");
        _derivedRead = Catch.Exception(DeriveWithoutTheCatalog);
    }

    [Fact] void should_refuse_the_run() => _specs.ExitCode.ShouldEqual(2);
    [Fact] void should_not_report_anything() => _specs.Text.ShouldBeEmpty();
    [Fact] void should_name_the_conflict() => _specs.Error.ShouldContain("IdentityMappingConflict");
    [Fact] void should_refuse_it_with_the_same_code_export_refuses_it_with() => _export.ExitCode.ShouldEqual(2);
    [Fact] void should_refuse_it_for_the_same_reason_export_refuses_it() => _export.Error.ShouldContain("IdentityMappingConflict");

    [Fact]
    void should_have_no_derived_read_to_run_with_instead() => _derivedRead.Message.ShouldContain("IdentityMappingConflict");

    void DeriveWithoutTheCatalog()
    {
        // The one derived folder read the CLI has, asked for directly and without consulting the catalog first.
        using var session = new ScreenplayMcpSession(new ScreenplayMcpRunner(), _root);
        session.Initialize();
        session.Call("open-workspace", new { path = _root });
    }
}
