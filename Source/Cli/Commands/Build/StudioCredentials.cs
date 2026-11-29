// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio;

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// The credentials this machine uses with Studio, kept in the operating system's credential store and never in the CLI's
/// configuration, an order, a prompt or a log.
/// </summary>
/// <param name="secrets">The credential store.</param>
internal sealed class StudioCredentials(IDirectSecretStore secrets)
{
    /// <summary>
    /// Creates a new builder token: 256 random bits as URL-safe base64, 43 characters.
    /// </summary>
    /// <returns>The token.</returns>
    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>
    /// Opens the credential store the connection uses.
    /// </summary>
    /// <param name="studio">The Studio connection.</param>
    /// <returns>The credentials.</returns>
    public static StudioCredentials For(StudioConfiguration studio) =>
        new(Select(studio.InsecureFileStore, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));

    /// <summary>
    /// Deletes the obsolete Studio tool entry after a verified sign-in.
    /// </summary>
    /// <param name="studio">The Studio connection.</param>
    /// <param name="cancellationToken">Cancels deletion.</param>
    public static async Task DeleteLegacy(StudioConfiguration studio, CancellationToken cancellationToken)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var native = DirectSecretStores.Select(false, home);
        var file = OperatingSystem.IsWindows() ? null : DirectSecretStores.Select(true, home);
        await DeleteLegacy(studio, native, file, cancellationToken);
    }

    /// <summary>
    /// Reads the builder token.
    /// </summary>
    /// <param name="studio">The Studio connection.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The token, or <see langword="null"/> when none is stored.</returns>
    public Task<string?> BuilderToken(StudioConfiguration studio, CancellationToken cancellationToken) => secrets.Read(studio.BuilderTokenKey, cancellationToken);

    /// <summary>
    /// Stores the builder token.
    /// </summary>
    /// <param name="studio">The Studio connection.</param>
    /// <param name="token">The token.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the token is stored.</returns>
    public Task SaveBuilderToken(StudioConfiguration studio, string token, CancellationToken cancellationToken) => secrets.Write(studio.BuilderTokenKey, token, cancellationToken);

    /// <summary>
    /// Selects the credential store. Windows uses an opaque store, because Direct's Windows store only accepts Direct token JSON.
    /// </summary>
    /// <param name="insecureFileStore">Whether the plaintext file store was requested.</param>
    /// <param name="home">The user's home folder.</param>
    /// <param name="platform">The platform name, or <see langword="null"/> for the current one.</param>
    /// <param name="windowsApi">The Windows credential API, or <see langword="null"/> for the native one.</param>
    /// <returns>The credential store.</returns>
    internal static IDirectSecretStore Select(bool insecureFileStore, string home, string? platform = null, IWindowsCredentialApi? windowsApi = null) =>
        !insecureFileStore && (platform == "windows" || (platform is null && OperatingSystem.IsWindows()))
            ? new WindowsStudioSecrets(windowsApi ?? new NativeWindowsCredentialApi(), WindowsStudioSecrets.BuilderPrefix, "the Studio builder token")
            : DirectSecretStores.Select(insecureFileStore, home, platform);

    internal static async Task DeleteLegacy(StudioConfiguration studio, IDirectSecretStore native, IDirectSecretStore? file, CancellationToken cancellationToken)
    {
        await native.Delete(studio.LegacyToolKey, cancellationToken);
        if (file is null) return;
        try
        {
            await file.Delete(studio.LegacyToolKey, cancellationToken);
        }
        catch (DirectoryNotFoundException)
        {
            // No plaintext store was created for this user.
        }
    }

    internal Task DeleteBuilderToken(StudioConfiguration studio) => secrets.Delete(studio.BuilderTokenKey, CancellationToken.None);

    internal async Task PublishBuilderToken(StudioConfiguration studio, string token, Action publish, CancellationToken cancellationToken)
    {
        // The new slot is unreachable through the active configuration until publication succeeds.
        try
        {
            await SaveBuilderToken(studio, token, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            publish();
        }
        catch
        {
            await secrets.Delete(studio.BuilderTokenKey, CancellationToken.None);
            throw;
        }
    }
}
