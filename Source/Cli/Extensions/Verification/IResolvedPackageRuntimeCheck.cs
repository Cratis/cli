// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.Verification;

internal interface IResolvedPackageRuntimeCheck : IExtensionRuntimeCheck
{
    Task<VerifyCheckResult> IExtensionRuntimeCheck.Run(ExtensionContract contract, string packageRoot, CancellationToken cancellationToken) =>
        Run(contract, packageRoot, new ExtensionVerifyOptions(), cancellationToken);

    Task<VerifyCheckResult> Run(ExtensionContract contract, string packageRoot, ExtensionVerifyOptions options, CancellationToken cancellationToken);
}
