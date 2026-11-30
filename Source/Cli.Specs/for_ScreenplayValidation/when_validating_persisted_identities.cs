// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_RenameScreenplayCommand.given;
using Cratis.Screenplay.Completeness;

namespace Cratis.Cli.for_ScreenplayValidation;

public class when_validating_persisted_identities : a_model_folder
{
    [Fact]
    public void should_bind_the_persisted_application_after_rename()
    {
        Rename(EventAddress, RenamedEvent).ShouldEqual(0);
        var before = File.ReadAllBytes(_catalog);
        var validation = new ScreenplayValidation();

        var result = validation.ValidateExecutable(_root);

        result.Executable.ShouldEqual(true);
        result.BindingCompilation!.Value!.Model!.Revision.ShouldEqual(Reopen().Compilation.Value!.Model!.Revision);
        File.ReadAllBytes(_catalog).SequenceEqual(before).ShouldBeTrue();
    }

    [Theory]
    [InlineData("source")]
    [InlineData("scoped")]
    [InlineData("executable")]
    public async Task should_refuse_a_stale_folder_catalog_without_consulting_it_for_a_file(string mode)
    {
        Rename(EventAddress, RenamedEvent).ShouldEqual(0);
        Write("independent.play", "concept Unrelated : Uuid");
        var file = mode == "scoped" ? _rootFile : Path.Combine(_root, "independent.play");
        string[] options = mode switch
        {
            "executable" => ["--executable"],
            "scoped" => ["--scope", "Projects"],
            _ => []
        };
        var cancellationToken = TestContext.Current.CancellationToken;
        var before = await File.ReadAllBytesAsync(_catalog, cancellationToken);

        await Run(["validate", _root, .. options]);
        _exitCode.ShouldEqual(1);
        await Run(["validate", file, .. options]);
        _exitCode.ShouldEqual(0);
        var after = await File.ReadAllBytesAsync(_catalog, cancellationToken);
        after.SequenceEqual(before).ShouldBeTrue();
    }

    [Fact]
    public void should_validate_the_persisted_scope_after_rename()
    {
        Rename(EventAddress, RenamedEvent).ShouldEqual(0);
        var workspace = Reopen();
        var validation = new ScreenplayValidation();

        validation.TryValidateScoped(_root, "Projects", CompletenessChecks.None, out var scoped, out _).ShouldBeTrue();

        scoped!.FileCount.ShouldEqual(workspace.Documents.Length);
        scoped.Executable.ShouldBeNull();
        scoped.Scoped!.WholeApplicationErrorCount.ShouldEqual(0);
    }
}
