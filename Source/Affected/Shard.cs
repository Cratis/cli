// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace Cratis.Affected;

/// <summary>
/// One of several runs that together run a selection once: every test class belongs to exactly one shard.
/// </summary>
/// <param name="Index">The shard, from 1.</param>
/// <param name="Count">How many shards there are.</param>
/// <remarks>
/// A class is assigned by a hash of its name, so every shard reaches the same split from the same build without
/// sharing anything, and the classes of a slow project spread over all shards.
/// </remarks>
public record Shard(int Index, int Count)
{
    /// <summary>
    /// Gets a value indicating whether the run is split at all.
    /// </summary>
    public bool Splits => Count > 1;

    /// <summary>
    /// Parses a shard written as index/count, for example 2/4.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <returns>The shard.</returns>
    /// <exception cref="ArgumentException">The text is not index/count with 1 &lt;= index &lt;= count.</exception>
    public static Shard Parse(string text)
    {
        var parts = text.Split('/');
        if (parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            && index >= 1
            && index <= count)
        {
            return new Shard(index, count);
        }

        throw new ArgumentException($"Unknown shard '{text}'; use index/count with 1 <= index <= count, for example 2/4.", nameof(text));
    }

    /// <summary>
    /// Tells whether this shard runs a unit.
    /// </summary>
    /// <param name="unit">A test class name, or a project path for a project that is not split.</param>
    /// <returns>True for exactly one shard of the count.</returns>
    public bool Owns(string unit) => Hash(unit) % (uint)Count == (uint)(Index - 1);

    /// <inheritdoc/>
    public override string ToString() => $"{Index}/{Count}";

    static uint Hash(string text)
    {
        // FNV-1a over UTF-8: stable across processes, platforms and runtime versions, which string.GetHashCode is not.
        var hash = 2166136261u;
        foreach (var value in Encoding.UTF8.GetBytes(text))
        {
            hash = (hash ^ value) * 16777619u;
        }

        return hash;
    }
}
