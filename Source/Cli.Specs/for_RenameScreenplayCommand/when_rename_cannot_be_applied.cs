// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenameScreenplayCommand;

public class when_rename_cannot_be_applied : given.a_model_folder
{
    [Theory]
    [InlineData("missing", 2)]
    [InlineData("rejected", 1)]
    [InlineData("journal", 2)]
    [InlineData("ambiguous", 2)]
    public async Task should_refuse_without_writing(string reason, int expected)
    {
        var address = reason switch { "missing" => "ProjectRegistered", "ambiguous" => "Projects", _ => EventAddress };
        if (reason == "ambiguous") Write("more-projects.play", "module Projects\n  feature Other\n    slice StateView Other");
        if (reason == "journal") Write(".screenplay/pending.json", "{}");
        var newName = reason == "rejected" ? "not an identifier" : RenamedEvent;
        var original = Snapshot();

        await Run("rename", address, newName, _root);

        _exitCode.ShouldEqual(expected);
        var current = Snapshot();
        current.Keys.SequenceEqual(original.Keys).ShouldBeTrue();
        foreach (var file in original) current[file.Key].SequenceEqual(file.Value).ShouldBeTrue();
        File.Exists(_catalog).ShouldBeFalse();
    }

    Dictionary<string, byte[]> Snapshot() => Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .ToDictionary(path => path, File.ReadAllBytes, StringComparer.Ordinal);
}
