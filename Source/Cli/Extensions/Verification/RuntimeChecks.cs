// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification.Backend;

namespace Cratis.Cli.Extensions.Verification;

/// <summary>
/// Creates the frontend and backend runtime checks in one place, so a real check replaces a stand-in with one line.
/// </summary>
public static class RuntimeChecks
{
    /// <summary>
    /// Creates the frontend check.
    /// </summary>
    /// <returns>The <see cref="IExtensionRuntimeCheck"/>.</returns>
    public static IExtensionRuntimeCheck Frontend() =>
        new UnavailableRuntimeCheck(ExtensionVerifyCodes.FrontendCheck, ExtensionVerifyCodes.FrontendNotRun, "The components were not registered or run against the Scene conformance kit (@cratis/scene.extensions): the CLI does not run frontends yet. Run the kit in the package's own specifications.");

    /// <summary>
    /// Creates the backend check.
    /// </summary>
    /// <returns>The <see cref="IExtensionRuntimeCheck"/>.</returns>
    public static IExtensionRuntimeCheck Backend() => Backend(null);

    /// <summary>
    /// Creates a backend check for a dedicated test instance.
    /// </summary>
    /// <param name="address">The instance origin, or <see langword="null"/> to skip the check.</param>
    /// <returns>The <see cref="IExtensionRuntimeCheck"/>.</returns>
    public static IExtensionRuntimeCheck Backend(Uri? address) => address is null
        ? new UnavailableRuntimeCheck(ExtensionVerifyCodes.BackendCheck, ExtensionVerifyCodes.BackendNotRun, "No backend address supplied; use --backend <address>.")
        : new BackendRuntimeCheck(address, TimeSpan.FromSeconds(30));

    /// <summary>
    /// Creates a verifier with the runtime checks the CLI has today.
    /// </summary>
    /// <returns>The <see cref="ExtensionVerifier"/>.</returns>
    public static ExtensionVerifier CreateVerifier() => CreateVerifier(null);

    /// <summary>
    /// Creates a verifier that checks a dedicated backend test instance when supplied.
    /// </summary>
    /// <param name="backendAddress">The backend origin.</param>
    /// <returns>The <see cref="ExtensionVerifier"/>.</returns>
    public static ExtensionVerifier CreateVerifier(Uri? backendAddress) => new(Frontend(), Backend(backendAddress));
}
