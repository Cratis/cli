// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Stage.Extensions.Protocol;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Cli.Extensions.for_BackendRuntimeCheck.given;

sealed class test_backend : IAsyncDisposable
{
    readonly WebApplication _app;

    public test_backend()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(Service);
        _app = builder.Build();
        _app.MapGrpcService<BackendService>();
    }

    public BackendService Service { get; } = new();

    public Uri Address => new(_app.Urls.Single());

    public Task Start() => _app.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    public sealed class BackendService : ExtensionBackend.ExtensionBackendBase
    {
        public TaskCompletionSource<DescribeRequest> Received { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Func<ServerCallContext, Task<DescribeResponse>> DescribeReply { get; set; } = _ => Task.FromResult(new DescribeResponse
        {
            ProtocolVersion = new Cratis.Stage.Extensions.Protocol.ProtocolVersion { Major = 1, Minor = 42 },
            Name = "Demo",
            Version = "2.1.0",
            Abilities = { new AbilityDeclaration { Name = "Ping", Effect = EffectClass.Idempotent, ContractMajor = 95 } }
        });

        public HealthResponse.Types.Status HealthStatus { get; set; } = HealthResponse.Types.Status.Serving;

        public bool HealthAfterDescribe { get; private set; }

        public override Task<DescribeResponse> Describe(DescribeRequest request, ServerCallContext context)
        {
            Received.TrySetResult(request);
            return DescribeReply(context);
        }

        public override Task<HealthResponse> Health(HealthRequest request, ServerCallContext context)
        {
            HealthAfterDescribe = Received.Task.IsCompletedSuccessfully;
            return Task.FromResult(new HealthResponse { Status = HealthStatus });
        }
    }
}
