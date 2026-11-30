// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Cratis.Cli.for_RenameScreenplayCommand;

public class when_a_model_changes_before_apply : given.a_model_folder
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_not_overwrite_source_or_catalog(bool changeCatalog)
    {
        Rename(EventAddress, RenamedEvent).ShouldEqual(0);
        var reference = File.ReadAllBytes(_rootFile);
        var declaration = File.ReadAllBytes(_eventsFile);
        var catalog = File.ReadAllBytes(_catalog);
        var change = changeCatalog ? "\n" : "\n// A competing source edit\n";
        var runner = new RacingRunner(() => File.AppendAllText(changeCatalog ? _catalog : _eventsFile, change));
        var command = new RenameScreenplayCommand(runner);
        var arguments = new[] { "screenplay", "rename", EventAddress.Replace("ProjectRegistered", RenamedEvent, StringComparison.Ordinal), "ProjectAdded", _root };
        var settings = new RenameScreenplaySettings { Address = arguments[2], NewName = arguments[3], Folder = _root, Quiet = true };

        var exit = command.Execute(new CommandContext(arguments, Substitute.For<IRemainingArguments>(), "rename", null), settings, TestContext.Current.CancellationToken);

        exit.ShouldEqual(2);
        File.ReadAllBytes(_rootFile).SequenceEqual(reference).ShouldBeTrue();
        File.ReadAllBytes(_eventsFile).SequenceEqual(changeCatalog ? declaration : [.. declaration, .. Encoding.UTF8.GetBytes(change)]).ShouldBeTrue();
        File.ReadAllBytes(_catalog).SequenceEqual(changeCatalog ? [.. catalog, .. Encoding.UTF8.GetBytes(change)] : catalog).ShouldBeTrue();
    }

    sealed class RacingRunner(Action race) : IScreenplayMcpRunner
    {
        public void Run(string? root, TextReader input, TextWriter output)
        {
            using var writer = new BeforeApply(output, race);
            new ScreenplayMcpRunner().Run(root, input, writer);
        }
    }

    sealed class BeforeApply(TextWriter output, Action race) : TextWriter
    {
        public override Encoding Encoding => output.Encoding;

        public override void WriteLine(string? value)
        {
            var response = JsonElement.Parse(value!);
            if (response.TryGetProperty("result", out var result) && result.TryGetProperty("structuredContent", out var content) &&
                content.TryGetProperty("proposalId", out _))
            {
                race();
            }

            output.WriteLine(value);
        }
    }
}
