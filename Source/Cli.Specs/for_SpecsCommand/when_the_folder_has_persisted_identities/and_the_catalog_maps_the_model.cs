// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_the_folder_has_persisted_identities;

public class and_the_catalog_maps_the_model : given.a_model_with_specifications
{
    string _beforeRename;
    string _catalogText;
    CommandOutcome _outcome;

    async Task Because()
    {
        _beforeRename = Row((await Run("specs", "--format", "json")).Report, RejectionSpecification).GetProperty("semanticId").GetString();
        PersistIdentities();
        _outcome = await Run("specs", "--format", "json");
        _catalogText = await File.ReadAllTextAsync(_catalog, TestContext.Current.CancellationToken);
    }

    [Fact] void should_run_the_specifications() => _outcome.ExitCode.ShouldEqual(0);

    [Fact]
    void should_keep_the_identity_of_a_renamed_specification()
    {
        // The catalog keeps a renamed specification's identity, so an id derived from its new address would differ.
        Row(_outcome.Report, RenamedRejectionSpecification).GetProperty("semanticId").GetString().ShouldEqual(_beforeRename);
    }

    [Fact] void should_report_every_specification() => Reported().Length.ShouldEqual(3);

    [Fact]
    void should_report_only_identities_the_catalog_holds() =>
        Reported().All(id => _catalogText.Contains(id, StringComparison.Ordinal)).ShouldBeTrue();

    string[] Reported() =>
        [.. _outcome.Report.GetProperty("results").EnumerateArray().Select(result => result.GetProperty("semanticId").GetString()!)];
}
