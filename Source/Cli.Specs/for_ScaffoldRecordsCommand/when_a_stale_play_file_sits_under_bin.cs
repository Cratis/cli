// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScaffoldRecordsCommand;

public class when_a_stale_play_file_sits_under_bin : given.a_model_folder
{
    int _second;

    async Task Because()
    {
        await Scaffold("Room", "name:String");
        Directory.CreateDirectory(Path.Combine(_root, "bin"));
        await File.WriteAllTextAsync(Path.Combine(_root, "bin", "stale.play"), "this is not valid screenplay {{{");
        await Scaffold("Guest", "name:String");
        _second = _exitCode;
    }

    [Fact] void should_still_scaffold_the_record() => _second.ShouldEqual(0);
}
