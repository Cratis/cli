// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Cli.for_RenderCommand.when_migrating_a_reducer;

[Collection(CliSpecsCollection.Name)]
public class and_the_migrated_slice_is_excluded : given.a_classic_reducer_destination
{
    byte[] _migratedConfiguration = [];

    async Task Establish()
    {
        _settings.MigrateReducer = [ReadModel];
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);
        var cancellationToken = TestContext.Current.CancellationToken;
        _migratedConfiguration = await File.ReadAllBytesAsync(_configuration, cancellationToken);
        _settings.MigrateReducer = [];

        var source = (await File.ReadAllTextAsync(_document, cancellationToken)).Replace(
            "        by id Uuid",
            "        by id Uuid\n      query Mine => Total[]\n        scoped to identity",
            StringComparison.Ordinal);
        await File.WriteAllTextAsync(_document, source, cancellationToken);

        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("MyApp"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument("model"), "model", "MyApp.play", source);
        var admissible = new SemanticModelCompiler().CompileAdmissible("MyApp", SemanticDocumentSet.Create([document], catalog));
        admissible.Compilation.Success.ShouldBeTrue();
        admissible.Exclusions.ShouldContain(exclusion => exclusion.Kind == SemanticExclusionKind.Slice &&
            exclusion.Address == "Orders/Ordering/Totals" && exclusion.Diagnostics.Any(diagnostic => diagnostic.Code == "PLAY0268"));
    }

    async Task Because() => _output = await Capture();

    [Fact] void should_succeed() => _output.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_report_the_exclusion() => (_output.Stdout + _output.Stderr).ShouldContain("CLI-RENDER-037");
    [Fact] void should_not_refuse_the_reducer_override() => (_output.Stdout + _output.Stderr).ShouldNotContain("STAGE-REDUCER-001");
    [Fact] void should_keep_the_reducer_configuration_unchanged() => File.ReadAllBytes(_configuration).ShouldEqual(_migratedConfiguration);
    [Fact] void should_plan_no_removals() => _plans[^1].Artifacts.RequiredRemovals.ShouldBeEmpty();
}
