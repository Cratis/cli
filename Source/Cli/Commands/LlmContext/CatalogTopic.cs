// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.LlmContext;

/// <summary>
/// Selects part of the command catalog by group or command path.
/// </summary>
internal static class CatalogTopic
{
    /// <summary>
    /// Finds a topic and prunes the catalog to its path and descendants.
    /// </summary>
    /// <param name="catalog">The full command catalog.</param>
    /// <param name="topic">A group or command path.</param>
    /// <param name="knownGroups">The top-level group names, for use if the topic is not found.</param>
    /// <returns>The pruned catalog, or null when no topic matches.</returns>
    internal static LlmContextDescriptor? Find(LlmContextDescriptor catalog, string topic, out IReadOnlyList<string> knownGroups)
    {
        var groups = catalog.CommandGroups.Where(group => group.Name != "(root)").ToArray();
        knownGroups = [.. groups.Select(group => group.Name)];
        var path = topic.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (path.Length == 0)
        {
            return null;
        }

        var group = FindGroup(groups, path[0]);
        var match = group is null
            ? FindRootCommand(catalog.CommandGroups, path)
            : Prune(group, path.AsSpan(1));
        if (match is null)
        {
            return null;
        }

        var commandPath = string.Join(' ', path);
        return catalog with
        {
            CommandGroups = [match],
            OutputFormatGuidance = catalog.OutputFormatGuidance with
            {
                PerCommand = [.. catalog.OutputFormatGuidance.PerCommand
                    .Where(advice => string.Equals(advice.Command, commandPath, StringComparison.OrdinalIgnoreCase) ||
                        advice.Command.StartsWith(commandPath + " ", StringComparison.OrdinalIgnoreCase))],
            },
        };
    }

    static CommandGroupDescriptor? FindRootCommand(IReadOnlyList<CommandGroupDescriptor> groups, ReadOnlySpan<string> path)
    {
        var root = FindGroup(groups, "(root)");
        return root is not null && path.Length == 1 ? Prune(root, path) : null;
    }

    static CommandGroupDescriptor? Prune(CommandGroupDescriptor group, ReadOnlySpan<string> path)
    {
        if (path.IsEmpty)
        {
            return group;
        }

        var name = path[0];
        var child = FindGroup(group.SubGroups, name);
        if (child is not null)
        {
            var match = Prune(child, path[1..]);
            return match is null ? null : group with { Commands = null, SubGroups = [match] };
        }

        var command = group.Commands?.FirstOrDefault(command => string.Equals(command.Name, name, StringComparison.OrdinalIgnoreCase));
        return command is not null && path.Length == 1 ? group with { Commands = [command], SubGroups = null } : null;
    }

    static CommandGroupDescriptor? FindGroup(IReadOnlyList<CommandGroupDescriptor>? groups, string name) =>
        groups?.FirstOrDefault(group => string.Equals(group.Name, name, StringComparison.OrdinalIgnoreCase));
}
