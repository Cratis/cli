// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScaffoldRecordsCommand;

public class when_scaffolding_the_same_record_twice : given.a_model_folder
{
    int _first;
    int _second;
    string _before;
    string _message;

    async Task Because()
    {
        await Scaffold("Room", "name:String");
        _first = _exitCode;
        _before = await File.ReadAllTextAsync(ModelFile);
        await Scaffold("Room", "name:String", "--into", "application.play");
        _second = _exitCode;
        _message = _error + _output;
    }

    [Fact] void should_write_the_first_time() => _first.ShouldEqual(0);
    [Fact] void should_refuse_the_collision_as_invalid_input() => _second.ShouldEqual(2);
    [Fact] void should_leave_the_model_untouched() => File.ReadAllText(ModelFile).ShouldEqual(_before);
    [Fact] void should_name_what_collides() => _message.ShouldContain("RoomId");
}
