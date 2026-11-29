// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio;

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// Registers this machine with a Studio organization as a builder and waits for a maintainer to approve it.
/// </summary>
[CommandEffect(CommandEffect.Mutating)]
[CliCommand(
    "connect",
    "Register this machine as a builder with a Studio organization. Shows a short code a maintainer types under Settings > Builders to approve it; the builder's token is created here and kept in the operating system's credential store.",
    Branch = typeof(BuildBranch))]
[CliExample("build", "connect", "--studio", "--organization", "acme")]
[CliExample("build", "connect", "--studio", "https://studio.example.com", "--organization", "acme")]
public sealed class BuildConnectCommand : AsyncCommand<BuildConnectSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, BuildConnectSettings settings, CancellationToken cancellationToken)
    {
        settings.WarnIfDeprecated(Console.Error);
        var format = settings.ResolveOutputFormat();
        var configuration = CliConfiguration.Load();
        var requested = StudioAddress.From(settings.Studio, settings.Organization);
        var studio = SelectConnection(configuration, requested.Url, requested.Organization);
        if (!Valid(studio))
        {
            OutputFormatter.WriteError(format, "Name the organization with --organization <name>. Add --studio <url> only for a Studio other than the hosted one.", errorCode: ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }
        studio.InsecureFileStore = settings.InsecureFileStore || studio.InsecureFileStore;
        try
        {
            _ = StudioOAuthAddress.Https(studio.Url);
            var client = BuilderTransport.Connect(studio.Url, studio.Organization);
            await AuthenticateBuilder(settings, studio, client, cancellationToken);
            var selection = new StudioSelection(configuration, studio);
            await selection.Stage(cancellationToken);
            await StudioSignIn.Connect(settings, studio, selection, cancellationToken);
            if (settings.NoWait) return ExitCodes.Success;

            var loop = new BuildLoop(client, (order, _, _) => Task.FromResult(new JsonObject()), BuildHostFactory.Log);
            var welcome = await loop.Connect(BuilderManifests.For(null, "cratis build"), cancellationToken);
            await client.Disconnect(cancellationToken);
            OutputFormatter.WriteMessage(format, $"{welcome.Name} is approved and connected to {studio.Organization}. Start building with 'cratis build run'.");
            return ExitCodes.Success;
        }
        catch (Exception exception) when (exception is StudioSignInRequired or StudioMcpError)
        {
            OutputFormatter.WriteError(format, exception.Message, errorCode: ExitCodes.AuthenticationErrorCode);
            return ExitCodes.AuthenticationError;
        }
        catch (StudioNotConnected invalid)
        {
            OutputFormatter.WriteError(format, invalid.Message, errorCode: ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }
        catch (StudioBuilderRefused refused)
        {
            OutputFormatter.WriteError(format, refused.Message, refused.CredentialRejected ? "Register again with 'cratis build connect --force'." : null, ExitCodes.AuthenticationErrorCode);
            return refused.CredentialRejected ? ExitCodes.AuthenticationError : ExitCodes.ServerError;
        }
        catch (Exception exception) when (exception is HttpRequestException or DirectAuthError)
        {
            OutputFormatter.WriteError(format, exception.Message, errorCode: ExitCodes.ConnectionErrorCode);
            return ExitCodes.ConnectionError;
        }
    }

    static async Task AuthenticateBuilder(BuildConnectSettings settings, StudioConfiguration studio, StudioBuilderClient client, CancellationToken cancellationToken)
    {
        var credentials = StudioCredentials.For(studio);
        var token = settings.Force ? null : await credentials.BuilderToken(studio, cancellationToken);
        if (studio.BuilderId is null || token is null)
        {
            token = StudioCredentials.NewToken();
            var name = settings.Name ?? studio.BuilderName ?? Environment.MachineName;
            var registration = await client.Register(name, Environment.MachineName, token, cancellationToken);
            studio.BuilderId = registration.BuilderId;
            studio.BuilderName = name;
            await credentials.SaveBuilderToken(studio, token, cancellationToken);
            AnsiConsole.MarkupLineInterpolated($"Registered [bold]{name}[/] with {studio.Organization}. Ask a maintainer to approve it in Studio under Settings > Builders with the code [bold]{registration.Code}[/] before {registration.Expires.ToLocalTime():t}.");
        }
        client.Authenticate(studio.BuilderId, token);
    }

    static StudioConfiguration SelectConnection(CliConfiguration configuration, string? url, string? organization)
    {
        var current = configuration.Studio;
        if (configuration.PendingStudio is { } pending && Matches(pending, url, organization)) return pending with { };
        if (current is not null && Matches(current, url, organization)) return current with { };
        return new() { Url = url ?? StudioAddress.Hosted, Organization = organization ?? string.Empty };
    }

    static bool Valid(StudioConfiguration studio) => studio.Organization.Length != 0 && Uri.TryCreate(studio.Url, UriKind.Absolute, out _);

    static bool Matches(StudioConfiguration current, string? url, string? organization)
    {
        if (url is not null && !Same(current.Url, url)) return false;
        return organization is null || organization == current.Organization;
    }

    static bool Same(string left, string right) => string.Equals(left.TrimEnd('/'), right.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
}
