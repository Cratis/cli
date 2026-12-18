// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Cratis.Cli.Commands.Direct;

/// <summary>
/// Bounds HTTP operations through response-body consumption, not just response headers.
/// </summary>
internal static class DirectHttp
{
    /// <summary>
    /// Creates the handler every Direct request uses. Revocation is checked, but a certificate whose revocation status cannot be
    /// determined (no reachable CRL or OCSP responder, as with current short-lived public certificates) is accepted, because refusing
    /// it makes sign-in impossible without protecting anyone; every other chain or name error still refuses the connection.
    /// </summary>
    /// <returns>The handler.</returns>
    internal static HttpClientHandler CreateHandler()
    {
        // The callback only relaxes the one case the platform cannot decide (unknown revocation status); everything else it refuses.
#pragma warning disable MA0039 // Deliberately narrow: see IsAcceptable.
        return new()
        {
            AllowAutoRedirect = false,
            CheckCertificateRevocationList = true,
            ServerCertificateCustomValidationCallback = (_, _, chain, errors) => IsAcceptable(chain, errors)
        };
#pragma warning restore MA0039
    }

    /// <summary>
    /// Says whether a server certificate is acceptable: valid, or invalid only because its revocation status is unknown.
    /// </summary>
    /// <param name="chain">The certificate chain.</param>
    /// <param name="errors">The policy errors found.</param>
    /// <returns><see langword="true"/> when the connection may proceed.</returns>
    internal static bool IsAcceptable(X509Chain? chain, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        if (errors != SslPolicyErrors.RemoteCertificateChainErrors || chain is null)
        {
            return false;
        }

        const X509ChainStatusFlags revocationUnknown = X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation;
        return chain.ChainStatus.All(status => (status.Status & ~revocationUnknown) == X509ChainStatusFlags.NoError);
    }

    internal static RequestDeadline Deadline(HttpClient http, CancellationToken cancellationToken, TimeProvider? timeProvider = null)
    {
        var maximum = TimeSpan.FromSeconds(15);
        var timeout = http.Timeout > TimeSpan.Zero && http.Timeout < maximum ? http.Timeout : maximum;
        return new RequestDeadline(timeout, timeProvider ?? TimeProvider.System, cancellationToken);
    }

    /// <summary>
    /// Owns both the request timer and its linkage to caller cancellation.
    /// </summary>
    internal sealed class RequestDeadline : IDisposable
    {
        readonly CancellationTokenSource _timer;
        readonly CancellationTokenSource _linked;

        internal RequestDeadline(TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
        {
            _timer = new CancellationTokenSource(timeout, timeProvider);
            _linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _timer.Token);
        }

        internal CancellationToken Token => _linked.Token;

        public void Dispose()
        {
            _linked.Dispose();
            _timer.Dispose();
        }
    }
}
