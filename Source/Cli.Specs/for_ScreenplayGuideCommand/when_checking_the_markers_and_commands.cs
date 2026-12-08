// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayGuideCommand;

public class when_checking_the_markers_and_commands : given.the_guide
{
    readonly List<string> _unresolved = [];

    async Task Because()
    {
        foreach (var fence in _fences.Where(fence => fence.Language == "bash"))
        {
            foreach (var line in fence.Body.Split('\n').Where(line => line.StartsWith("cratis ", StringComparison.Ordinal)))
            {
                var path = line["cratis ".Length..].Split(' ').TakeWhile(word => !word.StartsWith('-') && !word.StartsWith('<') && !word.EndsWith(".play", StringComparison.Ordinal));
                await RunCommand([.. path, "--help"]);
                if (_exitCode != ExitCodes.Success) _unresolved.Add(line);
            }
        }
    }

    [Fact]
    void should_only_use_known_markers() => _fences
        .Where(fence => fence.Language == "screenplay" && fence.Marker.Length > 0 && !fence.Marker.StartsWith("expect ", StringComparison.Ordinal) && fence.Marker != "excerpt")
        .ShouldBeEmpty();

    [Fact]
    void should_keep_every_excerpt_verbatim_in_a_complete_example() => _fences
        .Where(fence => fence.Marker == "excerpt" && !Complete.Any(complete => complete.Body.Contains(fence.Body.TrimEnd('\n'), StringComparison.Ordinal)))
        .ShouldBeEmpty();

    [Fact] void should_name_only_registered_commands() => _unresolved.ShouldBeEmpty();
}
