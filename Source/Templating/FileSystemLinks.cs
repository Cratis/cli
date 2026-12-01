// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating;

/// <summary>
/// Decides whether a file system entry redirects elsewhere. An entry is a link only when
/// <see cref="FileSystemInfo.LinkTarget"/> is not <see langword="null"/>: symbolic links on every OS (including dangling ones)
/// and Windows junctions and mount points. Other reparse points, such as cloud placeholders from OneDrive Files On-Demand, are not links.
/// </summary>
/// <remarks>
/// The result is a plain <see cref="bool"/> and inspection failures (<see cref="IOException"/>, <see cref="UnauthorizedAccessException"/>) propagate.
/// Security callers therefore fail closed by simply not catching: an entry that cannot be inspected is never reported as "not a link".
/// A path that does not exist is not a link.
/// </remarks>
internal static class FileSystemLinks
{
    /// <summary>
    /// Checks whether an entry is a link.
    /// </summary>
    /// <param name="entry">The entry to check.</param>
    /// <returns><see langword="true"/> when the entry is a link; <see langword="false"/> for regular and missing entries.</returns>
    public static bool IsLink(FileSystemInfo entry) => entry.LinkTarget is not null;

    /// <summary>
    /// Checks whether a path (file or directory) is a link.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <returns><see langword="true"/> when the path is a link; <see langword="false"/> for regular and missing paths.</returns>
    public static bool IsLink(string path) => IsLink(new FileInfo(path));
}
