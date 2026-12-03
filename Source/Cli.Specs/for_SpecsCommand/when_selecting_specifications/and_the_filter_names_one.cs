// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_selecting_specifications;

public class and_the_filter_names_one : given.a_model_with_specifications
{
    CommandOutcome _byAddress;
    CommandOutcome _bySemanticId;

    async Task Because()
    {
        var all = await Run("specs", "--format", "json");
        _byAddress = await Run("specs", "--filter", RejectionSpecification, "--format", "json");
        _bySemanticId = await Run("specs", "--filter", Row(all.Report, QuerySpecification).GetProperty("semanticId").GetString()!, "--format", "json");
    }

    [Fact] void should_run_the_selection_by_address() => _byAddress.ExitCode.ShouldEqual(0);
    [Fact] void should_still_report_everything_the_model_declares() => _byAddress.Report.GetProperty("discovered").GetInt32().ShouldEqual(3);
    [Fact] void should_select_only_the_named_specification() => _byAddress.Report.GetProperty("selected").GetInt32().ShouldEqual(1);
    [Fact] void should_execute_only_the_named_specification() => _byAddress.Report.GetProperty("executed").GetInt32().ShouldEqual(1);

    [Fact]
    void should_report_only_the_named_specification() =>
        _byAddress.Report.GetProperty("results").EnumerateArray().Single().GetProperty("address").GetString().ShouldEqual(RejectionSpecification);

    [Fact] void should_run_the_selection_by_semantic_id() => _bySemanticId.ExitCode.ShouldEqual(0);
    [Fact] void should_select_one_specification_by_semantic_id() => _bySemanticId.Report.GetProperty("selected").GetInt32().ShouldEqual(1);

    [Fact]
    void should_resolve_the_semantic_id_to_its_own_specification() =>
        _bySemanticId.Report.GetProperty("results").EnumerateArray().Single().GetProperty("address").GetString().ShouldEqual(QuerySpecification);
}
