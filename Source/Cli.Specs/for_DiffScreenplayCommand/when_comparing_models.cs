// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.for_RenameScreenplayCommand.given;

namespace Cratis.Cli.for_DiffScreenplayCommand;

public class when_comparing_models : a_model_folder
{
    [Theory]
    [InlineData("unchanged", true, 0)]
    [InlineData("changed", true, 2)]
    [InlineData("incomplete", false, null)]
    public async Task should_report_the_comparison_without_failing(string caseName, bool complete, int? declarationCount)
    {
        var before = Write("before.play", "module Projects\n  feature Registration\n    slice StateView Details");
        var after = caseName switch
        {
            "changed" => Write("after.play", "module Projects\n  feature Registration\n    slice StateView Other"),
            "incomplete" => Write("after.play", "not valid screenplay"),
            _ => before
        };

        await Run("diff", before, after, "--format", "json", "-o", "json-compact");

        _exitCode.ShouldEqual(0);
        var difference = JsonElement.Parse(_output).GetProperty("difference");
        var declarations = difference.GetProperty("sections").EnumerateArray().Single(section => section.GetProperty("section").GetString() == "declarations");
        declarations.GetProperty("complete").GetBoolean().ShouldEqual(complete);
        if (declarationCount is { } count) difference.GetProperty("declarations").GetArrayLength().ShouldEqual(count);
    }

    [Theory]
    [InlineData("identity")]
    [InlineData("address")]
    [InlineData("mixed")]
    public async Task should_match_by_identity_only_when_both_catalogs_are_persisted(string mode)
    {
        Rename(EventAddress, RenamedEvent).ShouldEqual(0);
        var before = OperatingCopy(mode != "address", "before");
        Rename(EventAddress.Replace("ProjectRegistered", RenamedEvent, StringComparison.Ordinal), "ProjectAdded").ShouldEqual(0);
        var after = OperatingCopy(mode == "identity", "after");

        await Run("diff", before, after, "--format", "json");

        _exitCode.ShouldEqual(0);
        var report = JsonElement.Parse(_output);
        report.GetProperty("before").GetProperty("persistedIdentities").GetBoolean().ShouldEqual(mode != "address");
        report.GetProperty("after").GetProperty("persistedIdentities").GetBoolean().ShouldEqual(mode == "identity");
        var difference = report.GetProperty("difference");
        difference.GetProperty("matching").GetString().ShouldEqual(mode == "identity" ? "identity" : "address");
        var changes = difference.GetProperty("declarations").EnumerateArray()
            .Where(change => change.GetProperty("declaration").GetProperty("kind").GetString() == "Event")
            .Select(change => change.GetProperty("change").GetString()).Order().ToArray();
        changes.SequenceEqual(mode == "identity" ? ["renamed"] : ["added", "removed"]).ShouldBeTrue();
    }

    [Fact]
    public async Task should_refuse_incompatible_persisted_applications()
    {
        var other = Directory.CreateTempSubdirectory("cratis-screenplay-other-").FullName;
        try
        {
            CopyTo(other, false);
            Rename(EventAddress, RenamedEvent).ShouldEqual(0);
            ScreenplayRename.Run(other, new() { Address = EventAddress, NewName = RenamedEvent }, new ScreenplayMcpRunner()).ExitCode.ShouldEqual(0);

            await Run("diff", _root, other, "--format", "json");

            _exitCode.ShouldEqual(2);
            _output.ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(other, true);
        }
    }

    string OperatingCopy(bool persisted, string folder)
    {
        var copy = Directory.CreateDirectory(Path.Combine(_root, $"../{Path.GetFileName(_root)}-{folder}")).FullName;
        _copies.Add(copy);
        CopyTo(copy, persisted);
        return copy;
    }

    void CopyTo(string copy, bool persisted)
    {
        File.Copy(_rootFile, Path.Combine(copy, Path.GetFileName(_rootFile)));
        File.Copy(_eventsFile, Path.Combine(copy, Path.GetFileName(_eventsFile)));
        if (persisted) File.Copy(_catalog, Path.Combine(Directory.CreateDirectory(Path.Combine(copy, ".screenplay")).FullName, "identities.json"));
    }

    readonly List<string> _copies = [];

    void Destroy()
    {
        foreach (var copy in _copies) Directory.Delete(copy, true);
    }
}
