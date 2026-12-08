// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_ScreenplayValidation.given;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.for_ScreenplayValidation.when_validating_executable;

public class and_the_requested_name_conflicts : a_folder_with_documents
{
    ValidatedScreenplay _result;

    void Establish()
    {
        WriteDocument("application.play", ValidSource);
        var workspace = ScreenplayModelSource.Load(_folder).Workspace;
        var state = PersistedIdentityStateSerializer.From(workspace) with { ApplicationName = "Library" };
        var metadata = Directory.CreateDirectory(Path.Combine(_folder, ".screenplay"));
        File.WriteAllBytes(Path.Combine(metadata.FullName, PersistedIdentityStateSerializer.FileName), PersistedIdentityStateSerializer.Serialize(state));
        _validation = new ScreenplayValidation("library");
    }

    void Because() => _result = _validation.ValidateExecutable(_folder);

    [Fact] void should_refuse_the_conflicting_name() => _result.Executable.ShouldEqual(false);
    [Fact] void should_report_the_name_conflict() => _result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain("CLI-VALIDATE-002");
}
