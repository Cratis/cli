// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Templating.Packages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Cratis.Cli.for_TemplateFeedAuthority.given;

public class a_feed : Specification
{
    const string Username = "test-user";
    const string Password = "test-password";
    const string Authorization = "Basic dGVzdC11c2VyOnRlc3QtcGFzc3dvcmQ=";

    protected const string PackagePath = "/packages/test.pkg/1.0.0/test.pkg.1.0.0.nupkg";
    protected const string Package = "template package bytes";
    protected const string VersionPath = "/packages/test.pkg/index.json";
    protected const string Version = "1.0.0";

    readonly ConcurrentQueue<(int Port, PathString Path, Authentication Authentication)> _requests = new();
    RSA _key;
    X509Certificate2 _certificate;
    WebApplication _app;
    SocketsHttpHandler _authenticatedHandler;
    HttpClient _anonymousClient;

    protected Uri FeedOrigin { get; private set; }
    protected Uri OtherOrigin { get; private set; }
    protected Uri HttpOrigin { get; private set; }
    protected Uri ResourceOrigin { get; set; }
    protected string? Redirect { get; set; }
    protected bool ReturnRedirectWithoutDestination { get; set; }
    protected NuGetClient Client { get; private set; }
    protected int RequestCount => _requests.Count;

    protected enum Authentication
    {
        None,
        Feed,
        Other
    }

    async Task Establish()
    {
        _key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", _key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var now = DateTimeOffset.UtcNow;
        _certificate = request.CreateSelfSigned(now.AddMinutes(-1), now.AddHours(1));

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(_certificate));
            options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(_certificate));
            options.Listen(IPAddress.Loopback, 0);
        });
        _app = builder.Build();
        _app.Use(async (context, next) =>
        {
            var authentication = context.Request.Headers.Authorization.ToString() switch
            {
                "" => Authentication.None,
                Authorization => Authentication.Feed,
                _ => Authentication.Other
            };
            _requests.Enqueue((context.Connection.LocalPort, context.Request.Path, authentication));
            await next(context);
        });
        _app.MapGet("/index.json", () => new
        {
            resources = new[] { new Dictionary<string, string> { ["@type"] = "PackageBaseAddress/3.0.0", ["@id"] = new Uri(ResourceOrigin, "packages/").AbsoluteUri } }
        });
        _app.MapGet(PackagePath, (HttpContext context) => ResourceResponse(context, Results.Text(Package)));
        _app.MapGet(VersionPath, (HttpContext context) => ResourceResponse(context, Results.Json(new { versions = new[] { Version } })));

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await _app.StartAsync(deadline.Token);
        var origins = _app.Urls.Select(url => new Uri(url)).ToArray();
        var https = origins.Where(origin => origin.Scheme == Uri.UriSchemeHttps).ToArray();
        FeedOrigin = https[0];
        OtherOrigin = https[1];
        HttpOrigin = origins.Single(origin => origin.Scheme == Uri.UriSchemeHttp);
        ResourceOrigin = FeedOrigin;

        _authenticatedHandler = CreateTransport();
        _anonymousClient = new HttpClient(CreateTransport());
        Client = new NuGetClient(_anonymousClient, _authenticatedHandler);
    }

    protected static NuGetFeed FeedAt(Uri source) => new("test", new Uri(source, "index.json").AbsoluteUri, Username, Password);

    protected Authentication[] RequestsAt(Uri origin, string? path = null) =>
        [.. _requests.Where(request => request.Port == origin.Port && (path is null || request.Path == path)).Select(request => request.Authentication)];

    protected async Task<string> DownloadFrom(Uri source)
    {
        await using var package = await Client.DownloadPackage(FeedAt(source), "Test.Pkg", Version).WaitAsync(TimeSpan.FromSeconds(15));
        using var reader = new StreamReader(package);
        return await reader.ReadToEndAsync();
    }

    protected Task<string> LatestVersionFrom(NuGetFeed feed) =>
        Client.GetLatestVersion(feed, "Test.Pkg").WaitAsync(TimeSpan.FromSeconds(15));

    IResult ResourceResponse(HttpContext context, IResult success)
    {
        if (ReturnRedirectWithoutDestination)
        {
            return Results.StatusCode(StatusCodes.Status302Found);
        }
        return Redirect is not null && context.Connection.LocalPort == FeedOrigin.Port
            ? Results.Redirect(Redirect)
            : success;
    }

    SocketsHttpHandler CreateTransport() => new()
    {
        UseProxy = false,
        ConnectCallback = ConnectToFixture,
        SslOptions = { RemoteCertificateValidationCallback = (_, certificate, _, _) => _certificate.Equals(certificate) }
    };

    async ValueTask<Stream> ConnectToFixture(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        // Exercise default-port origins without binding a privileged port or resolving external names.
        var port = context.DnsEndPoint.Port == 443 ? FeedOrigin.Port : context.DnsEndPoint.Port;
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(IPAddress.Loopback, port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    async Task Destroy()
    {
        _authenticatedHandler?.Dispose();
        _anonymousClient?.Dispose();
        await _app.DisposeAsync();
        _certificate.Dispose();
        _key.Dispose();
    }
}
