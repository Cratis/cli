// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Validates the options that only make sense together with `--verify`.
/// </summary>
internal static class RunVerifySettings
{
    /// <summary>
    /// Finds what is wrong with the verify options.
    /// </summary>
    /// <param name="settings">The run settings.</param>
    /// <returns>The error, or null when the options are consistent.</returns>
    internal static string? Error(RunSettings settings)
    {
        var smoke = settings.VerifyCommand is not null || settings.VerifyArguments is not null || settings.VerifyQuery is not null || settings.VerifyParameters is not null;
        if (!settings.Verify) return smoke ? "--verify-command, --verify-args, --verify-query and --verify-params need --verify." : null;
        if (settings.Detach) return "--verify cannot be combined with --detach: the verification always stops its sandbox.";
        if (string.Equals(settings.Engine, "eventmodel", StringComparison.Ordinal)) return "--verify requires the semantic engine; the eventmodel fallback cannot be verified.";
        if (settings.Packages is not null && settings.PackageSet is null) return "--packages needs --package-set.";
        if (settings.VerifyArguments is not null && settings.VerifyCommand is null) return "--verify-args needs --verify-command.";
        if (settings.VerifyParameters is not null && settings.VerifyQuery is null) return "--verify-params needs --verify-query.";
        if (settings.VerifyArguments is not null && Object(settings.VerifyArguments, scalarOnly: false) is null) return "--verify-args must be a JSON object.";
        if (settings.VerifyParameters is not null && Object(settings.VerifyParameters, scalarOnly: true) is null) return "--verify-params must be a JSON object of scalar values.";
        return null;
    }

    /// <summary>
    /// Turns a model's name into the identifier the Cratis target scaffold accepts, since the target refuses names a folder or title commonly has.
    /// </summary>
    /// <param name="name">The model's application name.</param>
    /// <returns>An identifier made of letters, digits and underscores that does not start with a digit.</returns>
    internal static string ApplicationIdentifier(string name)
    {
        var words = name.Split([.. name.Where(character => !char.IsAsciiLetterOrDigit(character))], StringSplitOptions.RemoveEmptyEntries);
        var identifier = string.Concat(words.Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        if (identifier.Length == 0) return "Model";
        return char.IsAsciiDigit(identifier[0]) ? $"_{identifier}" : identifier;
    }

    /// <summary>
    /// Parses a JSON object option.
    /// </summary>
    /// <param name="json">The option value.</param>
    /// <param name="scalarOnly">True to refuse nested objects and arrays.</param>
    /// <returns>The object's properties, or null when the value is not such an object.</returns>
    internal static IReadOnlyList<KeyValuePair<string, JsonElement>>? Object(string json, bool scalarOnly)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            var properties = document.RootElement.EnumerateObject().Select(property => KeyValuePair.Create(property.Name, property.Value.Clone())).ToArray();
            return scalarOnly && properties.Any(property => property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array) ? null : properties;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
