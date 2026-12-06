// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Stores a complete serialized Studio refresh grant in one Windows generic credential.</summary>
/// <param name="api">The native credential API.</param>
/// <param name="prefix">The credential target prefix; defaults to the one Studio grants use.</param>
/// <param name="credential">What the store holds, as named in failure messages.</param>
internal sealed class WindowsStudioSecrets(IWindowsCredentialApi api, string prefix = WindowsStudioSecrets.GrantPrefix, string credential = "Studio sign-in") : IDirectSecretStore
{
    /// <summary>The target prefix Studio grants use.</summary>
    internal const string GrantPrefix = "Cratis.Studio.";

    /// <summary>The target prefix the builder token has always used, kept so stored entries are not orphaned.</summary>
    internal const string BuilderPrefix = "Cratis.Direct.";

    const int MaximumBlobBytes = 2560;

    public Task<string?> Read(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(api.Read(prefix + key));
    }

    public Task Write(string key, string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Encoding.UTF8.GetByteCount(value) > MaximumBlobBytes)
        {
            throw new StudioMcpError($"Could not save {credential}: it exceeds the Windows credential size limit.");
        }

        var bytes = Encoding.UTF8.GetBytes(value);
        try
        {
            api.Write(prefix + key, bytes);
        }
        catch (DirectAuthError)
        {
            throw new StudioMcpError($"Could not save {credential} in Windows Credential Manager.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }

        return Task.CompletedTask;
    }

    public Task Delete(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        api.Delete(prefix + key);
        return Task.CompletedTask;
    }
}
