// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Text.RegularExpressions;
using Cratis.Cli.Commands.Build;

namespace Cratis.Cli.Commands.Ai.Usage;

internal sealed partial class AiUsageRedaction(string home, IEnumerable<string?> knownSecrets)
{
    readonly BuildRedaction _redaction = new(knownSecrets);
    readonly string _home = home.Replace('\\', '/');

    [GeneratedRegex("KEY|TOKEN|SECRET|PASSWORD", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SecretName { get; }

    internal static AiUsageRedaction FromEnvironment() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Where(entry => SecretName.IsMatch((string)entry.Key))
            .Select(entry => entry.Value?.ToString()));

    internal string Path(string value) => Text(_home.Length > 0 && value.Replace('\\', '/').StartsWith(_home, StringComparison.Ordinal)
        ? $"~{value[_home.Length..]}"
        : value);

    internal string Text(string value)
    {
        try
        {
            return _redaction.Redact(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return BuildRedaction.Mask;
        }
    }
}
