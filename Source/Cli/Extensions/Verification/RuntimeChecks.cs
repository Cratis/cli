// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification.Backend;
using Cratis.Cli.Extensions.Verification.Frontend;

namespace Cratis.Cli.Extensions.Verification;

/// <summary>
/// Creates the frontend and backend runtime checks and their opt-in defaults.
/// </summary>
public static class RuntimeChecks
{
    /// <summary>
    /// Creates the frontend check.
    /// </summary>
    /// <returns>The <see cref="IExtensionRuntimeCheck"/>.</returns>
    public static IExtensionRuntimeCheck Frontend() => Frontend(false);

    /// <summary>
    /// Creates a frontend check that inspects exports when package code is trusted.
    /// </summary>
    /// <param name="runFrontend">Whether to run the package's frontend code.</param>
    /// <returns>The <see cref="IExtensionRuntimeCheck"/>.</returns>
    public static IExtensionRuntimeCheck Frontend(bool runFrontend) => runFrontend
        ? new FrontendRuntimeCheck(new NodeRunner(), new EmbeddedFrontendHarness(), TimeSpan.FromSeconds(60))
        : new UnavailableRuntimeCheck(ExtensionVerifyCodes.FrontendCheck, ExtensionVerifyCodes.FrontendNotRun, "Frontend check runs package code; pass --run-frontend to run it.");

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
    /// Creates a verifier with both runtime checks opted out.
    /// </summary>
    /// <returns>The <see cref="ExtensionVerifier"/>.</returns>
    public static ExtensionVerifier CreateVerifier() => CreateVerifier(null);

    /// <summary>
    /// Creates a verifier that checks a dedicated backend test instance when supplied.
    /// </summary>
    /// <param name="backendAddress">The backend origin.</param>
    /// <returns>The <see cref="ExtensionVerifier"/>.</returns>
    public static ExtensionVerifier CreateVerifier(Uri? backendAddress) => CreateVerifier(backendAddress, false);

    /// <summary>
    /// Creates a verifier with the opted-in runtime checks.
    /// </summary>
    /// <param name="backendAddress">The backend origin.</param>
    /// <param name="runFrontend">Whether to run the package's frontend code.</param>
    /// <returns>The <see cref="ExtensionVerifier"/>.</returns>
    public static ExtensionVerifier CreateVerifier(Uri? backendAddress, bool runFrontend) => new(Frontend(runFrontend), Backend(backendAddress));
}
