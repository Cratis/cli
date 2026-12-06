// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Cli.Commands.Chronicle.Auth;

/// <summary>
/// Shows the current authentication status including user or client credentials.
/// </summary>
[LlmDescription("Shows the current authentication status including token expiry and the authenticated identity. Use to verify login state before running authenticated commands.")]
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("status", "Show current authentication status", Branch = typeof(ChronicleBranch.Auth))]
[CliExample("chronicle", "auth", "status")]
[LlmOutputAdvice("json", "JSON is structured for key-value parsing. Use JSON when checking auth state programmatically.")]
public class AuthStatusCommand : AsyncCommand<ChronicleSettings>
{
    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, ChronicleSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        var config = CliConfiguration.Load();
        var contextName = config.ActiveContextName;
        var ctx = config.GetCurrentContext();

        var selectedServer = ChronicleSettings.HasSavedLogin(ctx) ? settings.ResolveServer() : null;
        bool? loginMatchesServer = selectedServer is not null ? ChronicleSettings.LoginMatches(selectedServer, ctx) : null;

        var status = new AuthStatusInfo
        {
            Context = contextName,
            LoggedInUser = ctx.LoggedInUser,
            ClientId = ctx.ClientId,
            HasClientSecret = !string.IsNullOrWhiteSpace(ctx.ClientSecret),
            Server = ctx.Server is null ? null : ChronicleDiagnosticAddress.Format(ctx.Server),
            TokenServer = ctx.TokenServer is null ? null : ChronicleDiagnosticAddress.FormatBinding(ctx.TokenServer),
            LoginMatchesServer = loginMatchesServer
        };

        OutputFormatter.WriteObject(format, status, s =>
        {
            AnsiConsole.MarkupLine($"[bold]Context:[/]         {s.Context.EscapeMarkup()}");
            AnsiConsole.MarkupLine($"[bold]Server:[/]          {(s.Server ?? "(not set)").EscapeMarkup()}");
            AnsiConsole.WriteLine();

            if (!string.IsNullOrWhiteSpace(s.LoggedInUser))
            {
                AnsiConsole.MarkupLine("[bold]User Session:[/]");
                AnsiConsole.MarkupLine($"  Username: {s.LoggedInUser.EscapeMarkup()}");
                AnsiConsole.MarkupLine($"  Bound to: {(s.TokenServer ?? "(not set)").EscapeMarkup()}");
                if (s.LoginMatchesServer is false)
                {
                    AnsiConsole.MarkupLine($"[dim]  {LoginHint(selectedServer!, ctx)}[/]");
                }
            }
            else if (!string.IsNullOrWhiteSpace(s.ClientId))
            {
                AnsiConsole.MarkupLine("[bold]Client Credentials:[/]");
                AnsiConsole.MarkupLine($"  Client ID:     {s.ClientId.EscapeMarkup()}");
                AnsiConsole.MarkupLine($"  Client Secret: {(s.HasClientSecret ? "[dim]********[/]" : "[dim](not set)[/]")}");
            }
            else
            {
                AnsiConsole.MarkupLine("[dim]Not logged in — run 'cratis chronicle login <USERNAME>'[/]");
            }
        });

        return Task.FromResult(ExitCodes.Success);
    }

    static string LoginHint(string selectedServer, CliContext context)
    {
        if (ChronicleSettings.SelectsExplicitAuthentication(selectedServer))
        {
            return "The selected connection specifies authentication explicitly; the stored login is not used.";
        }

        return ChronicleDestination.HasLoginBinding(context)
            ? "The stored login cannot be used for the selected connection. Select the original TLS endpoint and trust settings, or run 'cratis chronicle login <USERNAME>' against the intended TLS endpoint."
            : ChronicleSettings.LoginRefreshHint;
    }

    sealed record AuthStatusInfo
    {
        public string Context { get; init; } = string.Empty;
        public string? LoggedInUser { get; init; }
        public string? ClientId { get; init; }
        public bool HasClientSecret { get; init; }
        public string? Server { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public string? TokenServer { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public bool? LoginMatchesServer { get; init; }
    }
}
