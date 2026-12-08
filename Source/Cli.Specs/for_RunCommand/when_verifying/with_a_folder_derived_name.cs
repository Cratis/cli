// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.for_RunCommand.when_verifying;

[Collection(CliSpecsCollection.Name)]
public class with_a_folder_derived_name : given.a_verifying_stage
{
    void Establish()
    {
        if (OperatingSystem.IsWindows()) return;
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "room-models")).FullName;
        File.Move(Path.Combine(_folder, "application.play"), Path.Combine(folder, "application.play"));
        _folder = folder;

        var workspace = ScreenplayModelSource.Load(_folder).Workspace;
        var state = PersistedIdentityStateSerializer.From(workspace);
        var metadata = Directory.CreateDirectory(Path.Combine(_folder, ".screenplay"));
        File.WriteAllBytes(Path.Combine(metadata.FullName, PersistedIdentityStateSerializer.FileName), PersistedIdentityStateSerializer.Serialize(state));
    }

    Task Because() => Verify(new RunSettings());

    [Unix.Fact] void should_pass_compile_and_target_admission() => (Steps["compile"], Steps["admission"]).ShouldEqual(("passed", "passed"));
}
