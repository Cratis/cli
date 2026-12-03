// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand;

public class when_choosing_the_model : given.a_model_with_specifications
{
    CommandOutcome _default;
    CommandOutcome _folder;
    CommandOutcome _file;

    async Task Because()
    {
        _default = await Run("specs", "--format", "json");
        _folder = await Run("specs", _root, "--format", "json");
        _file = await Run("specs", _modelFile, "--format", "json");
    }

    [Fact] void should_default_to_the_current_directory() => _default.Text.ShouldEqual(_folder.Text);
    [Fact] void should_read_a_single_file_with_its_imports() => _file.Report.GetProperty("discovered").GetInt32().ShouldEqual(3);
    [Fact] void should_pass_the_run_for_a_single_file() => _file.ExitCode.ShouldEqual(0);
}
