// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScaffoldRecordsCommand;

public class when_the_request_cannot_be_written : given.a_model_folder
{
    readonly List<string> _results = [];

    async Task Because()
    {
        string[][] refused =
        [
            ["room", "name:String"],
            ["Room"],
            ["Room", "name"],
            ["Room", "name:String", "name:Int"],
            ["Room", "id:Uuid"],
            ["Room", "name?:String"],
            ["Room", "name:Unknown"],
            ["Room", "name:String", "--references", "Missing"],
            ["Room", "name:String", "--slices", "edit,list"],
            ["Room", "name:String", "--slices", "add,list"],
            ["Room", "name:String", "--search", "nothing"]
        ];
        foreach (var args in refused)
        {
            await Scaffold(args);
            if (_exitCode != 2) _results.Add($"{string.Join(' ', args)} => {_exitCode}");
        }

        await Scaffold("Room", "name:String", "--into", "../escape.play");
        if (_exitCode != 2) _results.Add($"escape => {_exitCode}");
    }

    [Fact] void should_refuse_each_with_exit_code_two() => _results.ShouldBeEmpty();
    [Fact] void should_write_nothing() => Directory.EnumerateFileSystemEntries(_root).ShouldBeEmpty();
}
