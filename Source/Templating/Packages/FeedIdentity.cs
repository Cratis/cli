// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Templating.Packages;

/// <summary>
/// The stable canonical identity of a package feed, used to keep acquired packages and versions scoped to the
/// feed they came from. Remote feeds are identified by scheme, host, port and path only; local folder feeds by their
/// full path. Credentials, query strings and fragments are never part of the identity.
/// </summary>
public static class FeedIdentity
{
    /// <summary>
    /// Gets the canonical identity of a feed.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <returns>The canonical identity.</returns>
    public static string Of(NuGetFeed feed)
    {
        if (NuGetClient.IsLocalFolder(feed))
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(feed.Url));
        }

        if (Uri.TryCreate(feed.Url, UriKind.Absolute, out var uri)
            && (string.Equals(uri.Scheme, "http", StringComparison.Ordinal) || string.Equals(uri.Scheme, "https", StringComparison.Ordinal)))
        {
            var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
            var path = uri.GetComponents(UriComponents.Path, UriFormat.UriEscaped).Trim('/');
            return $"{uri.Scheme}://{uri.IdnHost.ToLowerInvariant()}{port}/{path}".TrimEnd('/');
        }

        // A remote address that cannot be read as an http(s) URL is identified only by a digest of its text,
        // so nothing it contains is written to the cache.
        return $"unrecognised:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(feed.Url)))}";
    }

    /// <summary>
    /// Gets the short directory-safe segment a feed's packages are cached under, relative to the store root.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <returns>The relative scope path.</returns>
    public static string ScopeOf(NuGetFeed feed)
    {
        var identity = Of(feed);
        if (PackageStorePath.Comparer.Equals("a", "A")) identity = identity.ToUpperInvariant();
        return Path.Combine("feeds", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..24]);
    }
}
