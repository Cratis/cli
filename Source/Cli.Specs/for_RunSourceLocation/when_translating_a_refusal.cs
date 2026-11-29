// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_RunSourceLocation;

public class when_translating_a_refusal : Specification
{
    DirectoryInfo _root;
    DirectoryInfo _outside;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory();
        _outside = Directory.CreateTempSubdirectory();
    }

    [Theory]
    [InlineData(false, false, "Billing.play", "Billing.play")]
    [InlineData(false, false, "sub/Billing.play", "sub/Billing.play")]
    [InlineData(false, true, "model/sub/Billing.play", "sub/Billing.play")]
    [InlineData(true, true, "model/input.play", "Original.play")]
    [InlineData(true, false, "input.play", "Original.play")]
    void should_report_the_original_host_location(bool file, bool seeded, string display, string original)
    {
        var root = _root.FullName;
        var mount = new RunSourceLocation(file ? new FileInfo(Path.Combine(root, "Original.play")) : new DirectoryInfo(root), seeded);
        var path = Path.GetFullPath(original, root);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
        mount.Translate(Issue(display)).SourceLocation.ShouldEqual($"{path}:7");
    }

    [Theory]
    [InlineData("../escape.play", 1)]
    [InlineData("/root.play", 1)]
    [InlineData("C:/root.play", 1)]
    [InlineData("sub\\root.play", 1)]
    [InlineData("sub//billing.play", 1)]
    [InlineData("sub/other\\billing.play", 1)]
    [InlineData("sub/./billing.play", 1)]
    [InlineData("bad\u009b.play", 1)]
    [InlineData("bad\u202e.play", 1)]
    [InlineData("Billing.play", 0)]
    void should_discard_invalid_coordinates(string path, int line) =>
        new RunSourceLocation(_root, false).Translate(Issue(path, line)).SourceLocation.ShouldBeNull();

    [Theory]
    [InlineData("missing.play", false)]
    [InlineData("cratis-sample-data.play", true)]
    void should_keep_an_unresolvable_coordinate_relative(string path, bool seeded) =>
        new RunSourceLocation(_root, seeded).Translate(Issue(path)).SourceLocation.ShouldEqual($"{path}:7");

    [Fact]
    void should_not_translate_a_file_below_a_link_to_an_outside_folder()
    {
        File.WriteAllText(Path.Combine(_outside.FullName, "Billing.play"), string.Empty);
        var link = Path.Combine(_root.FullName, "sub");
        if (OperatingSystem.IsWindows()) CreateJunction(link, _outside.FullName);
        else Directory.CreateSymbolicLink(link, _outside.FullName);
        new RunSourceLocation(_root, false).Translate(Issue("sub/Billing.play")).SourceLocation.ShouldEqual("sub/Billing.play:7");
    }

    static void CreateJunction(string link, string target)
    {
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("New-Item -ItemType Junction -Path $env:SPEC_LINK -Target $env:SPEC_TARGET -ErrorAction Stop | Out-Null");
        start.Environment["SPEC_LINK"] = link;
        start.Environment["SPEC_TARGET"] = target;
        using var create = Process.Start(start)!;
        create.WaitForExit();
        create.ExitCode.ShouldEqual(0);
    }

    static StageRuntimeIssue Issue(string path, int line = 7) => new("Command", "model", "STAGE-ESM-019") { Location = new(path, line) };

    void Destroy()
    {
        _root.Delete(true);
        _outside.Delete(true);
    }
}
