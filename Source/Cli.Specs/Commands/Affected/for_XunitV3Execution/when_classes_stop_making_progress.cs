// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_classes_stop_making_progress : given.a_script_runner
{
    int _exitCode;
    bool _childGone;

    protected override SpecHangLimits HangLimits => new(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(2));

    async Task Because()
    {
#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
        _exitCode = await RunAsync("""
            sleep 30 &
            echo "$!" > child.pid
            printf '\033[0m\033[37m%s\033[0m\n' '{"$type":"test-class-starting","TestClassUniqueID":"a","TestClassName":"StuckFixture"}'
            printf '\033[0m\033[37m%s\033[0m\n' '{"$type":"test-class-starting","TestClassUniqueID":"b","TestClassName":"RunningSpecs"}'
            printf '\033[0m\033[37m%s\033[0m\n' '{"$type":"test-starting","TestClassUniqueID":"b","TestUniqueID":"test","TestDisplayName":"RunningSpecs.SlowTest"}'
            printf '\033[0m\033[37m%s\033[0m\n' '{"$type":"test-class-construction-starting","TestClassUniqueID":"b","TestUniqueID":"test"}'
            wait
            """);
#pragma warning restore MA0136
        var pid = int.Parse(await File.ReadAllTextAsync(Path.Combine(DirectoryPath, "child.pid")), CultureInfo.InvariantCulture);
        _childGone = await ChildWentAway(pid);
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_fail_the_run() => _exitCode.ShouldEqual(125);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_name_the_project() => Error.ShouldContain("Fixture.csproj");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_name_the_class_that_stuck_in_setup() => Error.ShouldContain("StuckFixture");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_name_the_open_test() => Error.ShouldContain("RunningSpecs.SlowTest");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_stop_the_child_process() => _childGone.ShouldBeTrue();
}
