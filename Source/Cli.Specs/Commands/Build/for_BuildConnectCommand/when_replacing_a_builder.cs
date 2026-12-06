// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio;
using Cratis.Cli.Commands.Studio.given;
using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Build.for_BuildConnectCommand;

[Collection(CliSpecsCollection.Name)]
public class when_replacing_a_builder : Cli.given.a_temp_config_directory
{
    [Theory]
    [InlineData("connected", true)]
    [InlineData("connected", false)]
    [InlineData("no wait", true)]
    [InlineData("delete failed", false)]
    [InlineData("sign-in failed", true)]
    [InlineData("approval refused", true)]
    [InlineData("cancelled awaiting approval", true)]
    [InlineData("save failed", true)]
    [InlineData("save failed", false)]
    public async Task should_keep_the_working_registration_until_the_replacement_is_saved(string outcome, bool legacySlot)
    {
        const string oldToken = given.a_builder_client.Token;
        const string newId = "9a5f71ba-ddc3-4391-93c1-9471590f45f0";
        var binding = an_oauth_server.Binding with { Organization = "acme" };
        var original = new StudioConfiguration
        {
            Url = binding.StudioUrl,
            Organization = binding.Organization,
            BuilderId = given.a_builder_client.BuilderId,
            BuilderTokenSlot = legacySlot ? null : Guid.NewGuid()
        };
        new CliConfiguration { Studio = original }.Save();
        var snapshot = CliConfiguration.Load();
        var candidate = snapshot.Studio! with { };
        var credentialApi = new a_fake_credential_api { FailDeletes = outcome == "delete failed" };
        var credentials = new StudioCredentials(StudioCredentials.Select(false, _tempConfigHome, "windows", credentialApi));
        await credentials.SaveBuilderToken(original, oldToken, CancellationToken.None);
        var grants = await an_oauth_server.Seed();
        using var cancellation = new CancellationTokenSource();
        using var studio = new given.a_fake_studio();
        studio.Answer("registrations", HttpStatusCode.Created, $$"""{"builderId":"{{newId}}","code":"K7PM-3QXR","expires":"2026-11-07T09:00:00+00:00"}""");
        if (outcome == "approval refused") studio.Answer("connect", HttpStatusCode.Forbidden, """{"reason":"Builder refused."}""");
        else studio.Answer("connect", HttpStatusCode.OK, $$"""{"builderId":"{{newId}}","name":"Replacement","protocolVersion":1,"studioProtocolVersions":[1],"needsUpgrade":false,"waitSeconds":20,"leaseSeconds":90}""");
        studio.OnRequest = path =>
        {
            if (path == "connect" && outcome == "cancelled awaiting approval") cancellation.Cancel();
        };
        using var http = new HttpClient(studio);
        var client = new StudioBuilderClient(http, new Uri(binding.StudioUrl), binding.Organization);
        var selection = new StudioSelection(snapshot, candidate)
        {
            Configurations = new(new DirectRefreshLock(_tempConfigHome), save: config =>
            {
                if (outcome == "save failed") throw new IOException();
                config.Save();
            }),
            Cleanup = (_, _) => Task.CompletedTask,
            CredentialsFor = _ => credentials
        };
        var settings = new BuildConnectSettings { Force = true, NoWait = outcome == "no wait" };
        var connection = new StudioBuilderConnection(candidate, client, credentials, selection);
        var error = await Catch.Exception(() => connection.Connect(
            settings,
            async _ =>
            {
                CliConfiguration.Load().Studio.ShouldEqual(original);
                (await credentials.BuilderToken(original, CancellationToken.None)).ShouldEqual(oldToken);
                if (outcome == "sign-in failed") throw new StudioMcpError("Test sign-in failure");
                return (binding, grants, new StudioMcpGrant(1, binding, StudioMcpBinding.RequestedScopes, "replacement grant"));
            },
            cancellation.Token));

        var registeredToken = JsonNode.Parse(studio.BodiesTo("registrations").Single())!["token"]!.GetValue<string>();
        var active = CliConfiguration.Load().Studio!;
        var activeToken = await credentials.BuilderToken(active, CancellationToken.None);
        var previousToken = await credentials.BuilderToken(original, CancellationToken.None);
        if (outcome == "connected" || outcome == "no wait" || outcome == "delete failed")
        {
            error.ShouldBeNull();
            active.BuilderId.ShouldEqual(newId);
            activeToken.ShouldEqual(registeredToken);
            previousToken.ShouldEqual(outcome == "delete failed" ? oldToken : null);
        }
        else
        {
            switch (outcome)
            {
                case "sign-in failed": error.ShouldBeOfExactType<StudioMcpError>(); break;
                case "approval refused": error.ShouldBeOfExactType<StudioBuilderRefused>(); break;
                case "cancelled awaiting approval": (error is OperationCanceledException).ShouldBeTrue(); break;
                case "save failed": error.ShouldBeOfExactType<IOException>(); break;
            }
            active.BuilderId.ShouldEqual(original.BuilderId);
            activeToken.ShouldEqual(oldToken);
            previousToken.ShouldEqual(oldToken);
            (await credentials.BuilderToken(candidate, CancellationToken.None)).ShouldBeNull();
        }
    }
}
