// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.Secrets;

/// <summary>
/// Reads the passphrase from <c language="csharp">CRATIS_PASSPHRASE</c> or <c language="csharp">CRATIS_PASSPHRASE_FILE</c> and otherwise asks a fallback.
/// </summary>
/// <param name="fallback">The optional fallback.</param>
/// <param name="newFallsBackToCurrent">True when creating an environment, where <c language="csharp">CRATIS_PASSPHRASE</c> is also the new passphrase; false when changing it, where the new one must be given explicitly.</param>
public class EnvironmentPassphraseSource(IPassphraseSource? fallback = null, bool newFallsBackToCurrent = true) : IPassphraseSource
{
    /// <inheritdoc/>
    public string GetPassphrase() =>
        Read(PassphraseSources.PassphraseVariable, PassphraseSources.PassphraseFileVariable, rejectEmpty: false) ??
        fallback?.GetPassphrase() ??
        throw new EnvironmentException($"No passphrase available. Set {PassphraseSources.PassphraseVariable} or {PassphraseSources.PassphraseFileVariable}, or run interactively.");

    /// <inheritdoc/>
    public string GetNewPassphrase() =>
        Read(PassphraseSources.NewPassphraseVariable, PassphraseSources.NewPassphraseFileVariable, rejectEmpty: true) ??
        (newFallsBackToCurrent ? Read(PassphraseSources.PassphraseVariable, PassphraseSources.PassphraseFileVariable, rejectEmpty: true) : null) ??
        fallback?.GetNewPassphrase() ??
        throw new EnvironmentException($"No new passphrase available. Set {PassphraseSources.NewPassphraseVariable} or {PassphraseSources.NewPassphraseFileVariable}, or run interactively.");

    /// <summary>
    /// Reads a passphrase variable, or the file it names with trailing line endings removed.
    /// A file that is empty never falls through to another source. When <paramref name="rejectEmpty"/> is false the empty content is returned, so a store created with an empty passphrase can still be opened and rotated.
    /// </summary>
    /// <param name="variable">The variable holding the passphrase.</param>
    /// <param name="fileVariable">The variable naming the file.</param>
    /// <param name="rejectEmpty">True to refuse an empty file.</param>
    /// <returns>The passphrase, or null when neither variable is set.</returns>
    /// <exception cref="EnvironmentException">Thrown when the file does not exist, or is empty and <paramref name="rejectEmpty"/> is true.</exception>
    static string? Read(string variable, string fileVariable, bool rejectEmpty)
    {
        var direct = Environment.GetEnvironmentVariable(variable);
        if (!string.IsNullOrEmpty(direct))
        {
            return direct;
        }

        var file = Environment.GetEnvironmentVariable(fileVariable);
        if (string.IsNullOrEmpty(file))
        {
            return null;
        }

        if (!File.Exists(file))
        {
            throw new EnvironmentException($"{fileVariable} points to a file that does not exist: {file}");
        }

        var content = File.ReadAllText(file).TrimEnd('\r', '\n');
        if (rejectEmpty && content.Length == 0)
        {
            throw new EnvironmentException($"{fileVariable} points to a file that is empty: {file}");
        }

        return content;
    }
}
