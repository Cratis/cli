// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.LlmContext;

/// <summary>
/// A compact index of the command catalog.
/// </summary>
/// <param name="Tool">The tool name.</param>
/// <param name="Version">The version of the tool.</param>
/// <param name="Groups">The top-level command groups.</param>
/// <param name="Commands">The root commands.</param>
internal sealed record CommandIndex(
    string Tool,
    string Version,
    IReadOnlyList<CommandIndex.Entry> Groups,
    IReadOnlyList<CommandIndex.Entry> Commands)
{
    const int DescriptionLimit = 160;

    /// <summary>
    /// Gets the commands for further discovery.
    /// </summary>
    public Pointers Next { get; } = new("cratis screenplay guide", "cratis llm-context --topic <name>", "cratis llm-context --full");

    /// <summary>
    /// Builds a compact index from the generated catalog.
    /// </summary>
    /// <param name="catalog">The full command catalog.</param>
    /// <returns>An index of top-level groups and root commands.</returns>
    internal static CommandIndex From(LlmContextDescriptor catalog) => new(
        catalog.Tool,
        catalog.Version,
        [.. catalog.CommandGroups.Where(group => group.Name != "(root)").Select(group => new Entry(group.Name, group.Description))],
        [.. catalog.CommandGroups.Where(group => group.Name == "(root)")
            .SelectMany(group => group.Commands ?? [])
            .Select(command => new Entry(command.Name, Summarize(command.Description)))]);

    /// <summary>
    /// Formats the index as text with aligned names and descriptions.
    /// </summary>
    /// <returns>The text index.</returns>
    internal string AsText() => string.Join(
        Environment.NewLine,
        $"{Tool} {Version}: command index",
        $"Start modeling: {Next.Guide}",
        $"One group or command as JSON: {Next.Topic}",
        $"Every command with effect and requiresConfirmation: {Next.Full}",
        string.Empty,
        "Groups:",
        FormatEntries(Groups),
        string.Empty,
        "Commands:",
        FormatEntries(Commands));

    static string FormatEntries(IReadOnlyList<Entry> entries)
    {
        var width = entries.Count == 0 ? 0 : entries.Max(entry => entry.Name.Length);
        return string.Join(Environment.NewLine, entries.Select(entry => $"{entry.Name.PadRight(width)}  {entry.Description}"));
    }

    static string Summarize(string description)
    {
        var sentenceEnd = description.IndexOf(". ", StringComparison.Ordinal);
        var sentence = sentenceEnd < 0 ? description : description[..(sentenceEnd + 1)];
        return sentence.Length <= DescriptionLimit ? sentence : $"{sentence[..(DescriptionLimit - 3)].TrimEnd()}...";
    }

    /// <summary>
    /// A group or command listed in the index.
    /// </summary>
    /// <param name="Name">The group or command name.</param>
    /// <param name="Description">Its description.</param>
    internal sealed record Entry(string Name, string Description);

    /// <summary>
    /// Commands to learn more about the CLI.
    /// </summary>
    /// <param name="Guide">The command to start modeling.</param>
    /// <param name="Topic">The command to read part of the catalog.</param>
    /// <param name="Full">The command to read the full catalog.</param>
    internal sealed record Pointers(string Guide, string Topic, string Full);
}
