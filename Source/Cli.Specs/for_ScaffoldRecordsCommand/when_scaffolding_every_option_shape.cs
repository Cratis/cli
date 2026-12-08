// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScaffoldRecordsCommand;

public class when_scaffolding_every_option_shape : given.a_model_folder
{
    (bool Clean, int Specifications) _first;
    (bool Clean, int Specifications) _second;
    (bool Clean, int Specifications) _third;
    int _exitCodes;

    async Task Because()
    {
        await Scaffold("RoomType", "name:String");
        _exitCodes += _exitCode;
        await Scaffold("Room", "name:String", "capacity:Int", "price:Decimal", "active:Bool", "day:Date", "stamp:DateTime", "other:Uuid", "--references", "RoomType", "--search", "name,roomTypeId", "--into", "application.play");
        _exitCodes += _exitCode;
        _first = await Verify();
        await Scaffold("Booking", "title:String", "--slices", "add,list,screen", "--module", "Reservations", "--feature", "Bookings", "--plural", "Bookings", "--into", "application.play");
        _exitCodes += _exitCode;
        _second = await Verify();
        await Scaffold("Category", "label:String", "--into", "application.play");
        _exitCodes += _exitCode;
        _third = await Verify();
    }

    [Fact] void should_write_every_scaffold() => _exitCodes.ShouldEqual(0);
    [Fact] void should_compile_bind_admit_and_pass_specifications_with_references_and_search() => _first.Clean.ShouldBeTrue();
    [Fact] void should_stay_valid_with_a_slice_subset_and_explicit_names() => _second.Clean.ShouldBeTrue();
    [Fact] void should_pluralize_a_word_ending_in_y() => _third.Clean.ShouldBeTrue();
    [Fact] void should_write_specifications_for_each_slice() => _third.Specifications.ShouldBeGreaterThan(_second.Specifications);
}
