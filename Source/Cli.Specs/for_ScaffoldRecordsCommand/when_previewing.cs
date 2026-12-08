// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScaffoldRecordsCommand;

public class when_previewing : given.a_model_folder
{
    string _printed;

    async Task Because()
    {
        await Scaffold("Room", "name:String", "--dry-run");
        _printed = _output;
    }

    [Fact] void should_exit_successfully() => _exitCode.ShouldEqual(0);
    [Fact] void should_print_the_source() => _printed.ShouldContain("command AddRoom");
    [Fact] void should_write_nothing() => Directory.EnumerateFileSystemEntries(_root).ShouldBeEmpty();
}
