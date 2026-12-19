// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectHttp;

public class when_judging_a_server_certificate : Specification
{
    bool _valid;
    bool _nameMismatch;
    bool _noChain;
    bool _untrustedChain;

    void Because()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=untrusted.example", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.Build(certificate);

        _valid = DirectHttp.IsAcceptable(null, SslPolicyErrors.None);
        _nameMismatch = DirectHttp.IsAcceptable(chain, SslPolicyErrors.RemoteCertificateNameMismatch);
        _noChain = DirectHttp.IsAcceptable(null, SslPolicyErrors.RemoteCertificateChainErrors);
        _untrustedChain = DirectHttp.IsAcceptable(chain, SslPolicyErrors.RemoteCertificateChainErrors);
    }

    [Fact] void should_accept_a_valid_certificate() => _valid.ShouldBeTrue();
    [Fact] void should_refuse_a_name_mismatch() => _nameMismatch.ShouldBeFalse();
    [Fact] void should_refuse_chain_errors_it_cannot_inspect() => _noChain.ShouldBeFalse();
    [Fact] void should_refuse_a_chain_that_is_untrusted_not_merely_unrevocable() => _untrustedChain.ShouldBeFalse();
}
