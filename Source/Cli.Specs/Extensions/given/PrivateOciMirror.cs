// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Web;

namespace Cratis.Cli.Extensions;

sealed class PrivateOciMirror : IDisposable
{
    public const string Location = "oci://registry.internal/mirror";

    readonly FakeRegistryServer _server = new();
    readonly HttpClient _client;

    public PrivateOciMirror()
    {
        _server.Intercept = Respond;
        _client = new(_server, false);
    }

    public int ManifestWrites { get; private set; }

    public RegistryHttp Connect() => new(_client, new FixedCredentials(new("mirror-ci", "fixture-password", null)));

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
    }

    HttpResponseMessage? Respond(HttpRequestMessage request)
    {
        if (request.RequestUri!.Host != "registry.internal") return new(HttpStatusCode.BadGateway);
        if (request.Headers.Authorization?.Scheme != "Basic")
        {
            var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            challenge.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Basic", "realm=\"mirror\""));
            return challenge;
        }

        var path = request.RequestUri.AbsolutePath;
        if (request.Method == HttpMethod.Post)
        {
            return new(HttpStatusCode.Accepted) { Headers = { Location = new(path + "fixture", UriKind.Relative) } };
        }

        if (request.Method != HttpMethod.Put) return null;
        var upload = path.IndexOf("/blobs/uploads/", StringComparison.Ordinal);
        var content = request.Content!.ReadAsByteArrayAsync().GetAwaiter().GetResult();
        if (upload >= 0)
        {
            var digest = HttpUtility.ParseQueryString(request.RequestUri.Query)["digest"];
            if (digest != FakeRegistryServer.DigestOf(content)) return new(HttpStatusCode.BadRequest);
            _server.Serve($"{path[..upload]}/blobs/{digest}", "application/octet-stream", content);
        }
        else
        {
            ManifestWrites++;
            _server.Serve(path, OciExtensionRegistry.ManifestMediaType, content);
        }

        return new(HttpStatusCode.Created);
    }
}
