// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_the_folder_has_persisted_identities;

public class and_the_catalog_no_longer_maps_the_model : given.a_model_with_specifications
{
    CommandOutcome _specs;
    CommandOutcome _export;

    void Establish()
    {
        PersistIdentities();
        File.Move(_modelFile, Path.Combine(_root, "renamed.play"));
    }

    async Task Because()
    {
        _specs = await Run("specs");
        _export = await Run("screenplay", "export");
    }

    [Fact] void should_refuse_the_run() => _specs.ExitCode.ShouldEqual(2);
    [Fact] void should_not_report_anything() => _specs.Text.ShouldBeEmpty();
    [Fact] void should_name_the_conflict() => _specs.Error.ShouldContain("IdentityMappingConflict");
    [Fact] void should_refuse_it_with_the_same_code_export_refuses_it_with() => _export.ExitCode.ShouldEqual(2);
    [Fact] void should_refuse_it_for_the_same_reason_export_refuses_it() => _export.Error.ShouldContain("IdentityMappingConflict");
}
