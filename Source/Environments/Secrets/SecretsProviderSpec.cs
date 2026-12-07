// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.Secrets;

/// <summary>
/// A parsed secrets provider specification such as <c language="csharp">passphrase</c>, <c language="csharp">azurekeyvault://my-vault/my-project</c> or <c language="csharp">hashivault://vault.example.com:8200/secret/cratis</c>.
/// </summary>
/// <param name="Kind">The provider kind.</param>
/// <param name="Target">The part after the scheme, empty for the passphrase provider.</param>
/// <param name="Text">The normalized specification stored in the environment file.</param>
public record SecretsProviderSpec(SecretsProviderKind Kind, string Target, string Text)
{
    /// <summary>
    /// Parses a provider specification. <c language="csharp">azure-keyvault://</c> is accepted as an alias of <c language="csharp">azurekeyvault://</c>, with syntax <c language="csharp">azurekeyvault://&lt;vault&gt;[/&lt;prefix&gt;]</c>;
    /// <c language="csharp">hashivault+http://</c> selects plain HTTP for development servers.
    /// </summary>
    /// <param name="text">The specification.</param>
    /// <returns>The parsed specification.</returns>
    /// <exception cref="EnvironmentException">Thrown when the specification is not recognized.</exception>
    public static SecretsProviderSpec Parse(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || string.Equals(text, EnvironmentDocument.PassphraseProvider, StringComparison.OrdinalIgnoreCase))
        {
            return new(SecretsProviderKind.Passphrase, string.Empty, EnvironmentDocument.PassphraseProvider);
        }

        if (ParseAzure(text) is { } azure)
        {
            return azure;
        }

        foreach (var prefix in new[] { "hashivault://", "hashivault+http://" })
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var target = text[prefix.Length..];
                ParseVaultTarget(target);
                return new(SecretsProviderKind.HashiCorpVault, target, prefix.ToLowerInvariant() + target);
            }
        }

        throw new EnvironmentException($"Unknown secrets provider '{text}'. Use passphrase, azurekeyvault://<vault>[/<prefix>] or hashivault://<address>/<mount>[/<path>].");
    }

    internal static (string Vault, string? Prefix) ParseAzureTarget(string target)
    {
        if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return ParseAzureUrl(target);
        }

        var parts = target.Split('/', 2);
        var prefix = parts.Length == 2 && parts[1].Length > 0 ? parts[1] : null;
        return (parts[0], ValidateAzurePrefix(prefix));
    }

    internal static string? ValidateAzurePrefix(string? prefix) => prefix is null || IsValidAzurePrefix(prefix)
        ? prefix
        : throw new EnvironmentException("An Azure Key Vault prefix must be 1-63 letters, digits or dashes, not starting or ending with a dash: azurekeyvault://<vault>[/<prefix>]");

    internal static (string Authority, string Mount, string? Prefix) ParseVaultTarget(string target)
    {
        var parts = target.Split('/', 2);
        if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]))
        {
            throw MissingVaultAddressOrMount();
        }

        var segments = TrimLeadingSlash(parts[1]).Split('/', 2);
        if (string.IsNullOrWhiteSpace(segments[0]))
        {
            throw MissingVaultAddressOrMount();
        }

        // One trailing separator after the mount means no prefix, unlike a supplied prefix that normalizes to empty.
        var prefix = segments.Length == 2 && segments[1].Length > 0 ? TrimEdgeSlash(segments[1]) : null;
        return (parts[0], segments[0], prefix);
    }

    static SecretsProviderSpec? ParseAzure(string text)
    {
        foreach (var scheme in new[] { "azurekeyvault://", "azure-keyvault://" })
        {
            if (text.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) && text.Length > scheme.Length)
            {
                var target = text[scheme.Length..].TrimEnd('/');
                ParseAzureTarget(target);
                return new(SecretsProviderKind.AzureKeyVault, target, $"azurekeyvault://{target}");
            }
        }

        return null;
    }

    static (string Vault, string? Prefix) ParseAzureUrl(string target)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri))
        {
            throw new EnvironmentException("Invalid Azure Key Vault URL. Use azurekeyvault://<vault>[/<prefix>].");
        }

        // Validate the supplied path before Uri can decode or remove path segments.
        var originAndPath = target.Split(['?', '#'], 2)[0];
        var pathStart = originAndPath.IndexOfAny(['/', '\\'], "https://".Length);
        var path = pathStart < 0 ? string.Empty : originAndPath[pathStart..].Trim('/');
        return path.Length == 0 ? (target, null) : (uri.GetLeftPart(UriPartial.Authority), ValidateAzurePrefix(path));
    }

    static bool IsValidAzurePrefix(string prefix) =>
        prefix.Length is >= 1 and <= 63 && prefix[0] != '-' && prefix[^1] != '-' &&
        prefix.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');

    static EnvironmentException MissingVaultAddressOrMount() =>
        new("A HashiCorp Vault provider needs an address and a KV v2 mount: hashivault://<address>/<mount>[/<path>]");

    static string TrimLeadingSlash(string path) => path.StartsWith('/') ? path[1..] : path;

    static string TrimEdgeSlash(string path) => TrimLeadingSlash(path.EndsWith('/') ? path[..^1] : path);
}
