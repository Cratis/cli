// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Stage.Contracts.Rendering;

namespace Cratis.Cli.for_CratisRenderTarget;

public class when_planning_a_command_that_records_a_caller_claim : given.a_cratis_render_target
{
    static readonly string _source = string.Join('\n', [
        "identity",
        "  department String from claim \"department\"",
        "module Directory",
        "  feature Registration",
        "    slice StateChange RegisterRequest",
        "      command RegisterRequest",
        "        id String identifier",
        "        produces RequestRegistered",
        "          for id",
        "          department = $identity.department",
        "      event RequestRegistered",
        "        department String"
    ]);

    SemanticCompilation _compilation = null!;
    SemanticExecutionPlan _executionPlan = null!;
    ArtifactRenderPlan _result = null!;

    void Establish() => (_compilation, _executionPlan) = Compile(_source, "Directory");

    void Because() => _result = _target.Plan(_compilation, _executionPlan, null, null, [], [], [], [], []);

    [Fact] void should_not_report_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_succeed() => _result.Success.ShouldBeTrue();
}
