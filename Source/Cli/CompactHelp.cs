// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Spectre.Console.Rendering;

namespace Cratis.Cli;

/// <summary>
/// Flattens the framework's help sections without reimplementing command discovery or option formatting.
/// </summary>
/// <param name="sections">The framework's help sections in display order.</param>
internal sealed class CompactHelp(IEnumerable<IRenderable> sections) : IRenderable
{
    const int UnwrappedWidth = int.MaxValue;

    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => new(0, maxWidth);

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        foreach (var section in sections)
        {
            var lines = section is Grid grid
                ? grid.Rows.Select(row => FormatRow(row, options))
                : Lines(section, options);
            foreach (var line in lines)
            {
                if (line.Length == 0) continue;
                yield return new Segment(line);
                yield return Segment.LineBreak;
            }
        }
    }

    static string FormatRow(GridRow row, RenderOptions options)
    {
        var cells = row.Select(cell => string.Join(' ', Lines(cell, options))).ToArray();
        return cells switch
        {
            ["", _, ""] => string.Empty, // The options grid's standalone Default column header.
            [var name, var defaultValue, var description] =>
                Join(name, description) + (defaultValue.Length == 0 ? string.Empty : $" (default: {defaultValue})"),
            _ => string.Join("  ", cells.Where(cell => cell.Length != 0))
        };
    }

    static string Join(string name, string description) => description.Length == 0 ? name : $"{name}  {description}";

    static string[] Lines(IRenderable section, RenderOptions options) =>
        string.Concat(section.Render(options, UnwrappedWidth).Select(segment => segment.IsLineBreak ? "\n" : segment.Text))
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
