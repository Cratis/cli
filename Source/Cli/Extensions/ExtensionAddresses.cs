// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Extensions;

internal static partial class ExtensionAddresses
{
    internal const string InvalidReference = "(invalid extension reference)";

    [GeneratedRegex(@"\Anpm:(?:@[a-zA-Z0-9._-]+/)?[a-zA-Z0-9._-]+\z|\A[a-zA-Z0-9][a-zA-Z0-9._:/-]*\z", RegexOptions.None, 1000)]
    private static partial Regex ReferencePattern { get; }

    [GeneratedRegex(@"\A[0-9A-Za-z][0-9A-Za-z.+-]*\z", RegexOptions.None, 1000)]
    private static partial Regex VersionPattern { get; }

    internal static bool IsVersion(string version) => VersionPattern.IsMatch(version);

    internal static void RequireReference(string reference)
    {
        if (!ReferencePattern.IsMatch(reference) || reference.Contains("://", StringComparison.Ordinal))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, InvalidReference, "An extension reference is not a valid package name.");
        }
    }

    internal static void RequirePublisher(string publisher)
    {
        if (string.IsNullOrWhiteSpace(publisher) || HasUrlOptions(publisher) || HasUnsafePublisherAuthority(publisher))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, InvalidReference, "An extension publisher has an invalid identity.");
        }
    }

    internal static bool IsLoopback(string host) => host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));

    internal static bool IsHttps(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host.Length > 0 && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;

    internal static bool IsRegistryUri(Uri uri) => IsHttps(uri) || (uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttp &&
        IsLoopback(uri.Host) && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0);

    internal static bool TryRegistrySource(string value, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? uri)
    {
        if (!Uri.TryCreate("https" + value[3..], UriKind.Absolute, out uri)) return false;
        return IsHttps(uri) && uri.Query.Length == 0;
    }

    static bool HasUrlOptions(string value) => value.Contains('?') || value.Contains('#');

    static bool HasUnsafePublisherAuthority(string publisher) => publisher.Contains("://", StringComparison.Ordinal) &&
        (!Uri.TryCreate(publisher, UriKind.Absolute, out var uri) || uri.UserInfo.Length > 0);
}
