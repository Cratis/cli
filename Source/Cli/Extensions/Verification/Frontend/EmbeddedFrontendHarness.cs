// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Compression;

namespace Cratis.Cli.Extensions.Verification.Frontend;

internal sealed class EmbeddedFrontendHarness : IFrontendHarness
{
    public async Task Extract(string destination, CancellationToken cancellationToken)
    {
        await using var archive = typeof(EmbeddedFrontendHarness).Assembly.GetManifestResourceStream("Cratis.Cli.Extensions.Verification.Frontend.Harness.zip")
            ?? throw new InvalidDataException("The embedded frontend verification harness is missing.");
        await ZipFile.ExtractToDirectoryAsync(archive, destination, cancellationToken);
    }
}
