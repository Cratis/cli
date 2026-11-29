// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;
using Cratis.Stage.Extensions.Protocol;
using Grpc.Core;
using Grpc.Net.Client;

namespace Cratis.Cli.Extensions.Verification.Backend;

internal sealed class BackendRuntimeCheck(Uri address, TimeSpan timeout) : IResolvedPackageRuntimeCheck
{
    const string Check = ExtensionVerifyCodes.BackendCheck;
    const string Code = ExtensionVerifyCodes.BackendNotRun;
    const int ProtocolMajor = 1;

    public async Task<VerifyCheckResult> Run(ExtensionContract contract, string packageRoot, ExtensionVerifyOptions options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = handler });
        var client = new Cratis.Stage.Extensions.Protocol.ExtensionBackend.ExtensionBackendClient(channel);
        var deadline = DateTime.UtcNow + timeout;
        var notCompared = options.PackageVersion is null ? ", and package version (unknown for folders)" : string.Empty;
        var diagnostics = new List<VerifyDiagnostic>
        {
            new(Check, Code, VerifySeverity.Info, $"Not compared: ability major versions and outcomes, setting requiredness, HTTP routes{notCompared}.")
        };
        var rpc = "Describe";
        try
        {
            var request = new DescribeRequest
            {
                ProtocolVersion = new Cratis.Stage.Extensions.Protocol.ProtocolVersion { Major = ProtocolMajor, Minor = 0 },
                PackageDigest = options.PackageDigest ?? string.Empty
            };
            var description = await client.DescribeAsync(request, deadline: deadline, cancellationToken: cancellationToken);
            if (description.ProtocolVersion?.Major != ProtocolMajor)
            {
                diagnostics.Add(Error($"Describe protocol major: expected {ProtocolMajor}, got {description.ProtocolVersion?.Major.ToString() ?? "no version"}."));
            }
            else
            {
                diagnostics.AddRange(BackendExpectations.Differences(contract, options.PackageVersion, description).Select(Error));
                rpc = "Health";
                var health = await client.HealthAsync(new HealthRequest(), deadline: deadline, cancellationToken: cancellationToken);
                if (health.Status != HealthResponse.Types.Status.Serving)
                {
                    diagnostics.Add(Error($"Health: expected Serving, got {health.Status}."));
                }
            }
        }
        catch (RpcException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            diagnostics.Add(Error($"{rpc} RPC failed: {exception.StatusCode}."));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new(Check, diagnostics.Exists(finding => finding.Severity == VerifySeverity.Error) ? VerifyStatus.Failed : VerifyStatus.Passed, diagnostics);
    }

    static VerifyDiagnostic Error(string message) => new(Check, Code, VerifySeverity.Error, message);
}
