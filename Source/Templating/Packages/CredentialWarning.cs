// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.Packages;

/// <summary>
/// Emits the once-per-process warning that template feed credentials were ignored.
/// </summary>
/// <param name="write">Writes the warning text.</param>
internal sealed class CredentialWarning(Action<string> write)
{
    int _emitted;

    internal static CredentialWarning Default { get; } = new(message => Console.Error.WriteLine(message));

    internal void Emit(NuGetConfigPaths.CredentialBlock block)
    {
        if (Interlocked.Exchange(ref _emitted, 1) != 0)
        {
            return;
        }

        var reason = block == NuGetConfigPaths.CredentialBlock.RepositoryConfig
            ? "a NuGet config was found in the working directory or an ancestor directory."
            : "the NuGet config or its search path could not be verified.";
        write($"Warning: Template feed credentials were ignored because {reason} Template feeds are used anonymously. In CI, define the feeds and %TOKEN% credentials in the user-level NuGet config instead.");
    }
}
