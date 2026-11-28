// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Stores a complete serialized Studio refresh grant in one Windows generic credential.</summary>
/// <param name="api">The native credential API.</param>
internal sealed class WindowsStudioSecrets(IWindowsCredentialApi api) : IDirectSecretStore
{
    const int MaximumBlobBytes = 2560;
    const string Prefix = "Cratis.Studio.";

    public Task<string?> Read(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(api.Read(Prefix + key));
    }

    public Task Write(string key, string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Encoding.UTF8.GetByteCount(value) > MaximumBlobBytes)
        {
            throw new StudioMcpError("Could not save Studio sign-in: the grant exceeds the Windows credential size limit.");
        }

        var bytes = Encoding.UTF8.GetBytes(value);
        try
        {
            api.Write(Prefix + key, bytes);
        }
        catch (DirectAuthError)
        {
            throw new StudioMcpError("Could not save Studio sign-in in Windows Credential Manager.");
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
        api.Delete(Prefix + key);
        return Task.CompletedTask;
    }
}
