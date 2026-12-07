// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using Cratis.Chronicle.Contracts.Queries;
using Grpc.Core;

namespace Cratis.Cli.Commands.Chronicle;

/// <summary>
/// Base class for all CLI commands that need a Chronicle connection.
/// </summary>
/// <typeparam name="TSettings">The settings type for this command.</typeparam>
public abstract class ChronicleCommand<TSettings> : AsyncCommand<TSettings>
    where TSettings : ChronicleSettings
{
    /// <summary>
    /// Gets a value indicating whether this command wraps execution in an <see cref="AnsiConsole.Status"/> spinner.
    /// Override and return <see langword="false"/> for commands that manage their own interactive display (e.g. live dashboards).
    /// </summary>
    protected virtual bool UseStatusSpinner => true;

    /// <summary>
    /// Gets a value indicating whether Chronicle only allows this command for an administrator.
    /// When it refuses the call, the error points at `cratis chronicle login`.
    /// </summary>
    protected virtual bool RequiresAdministrator => false;

    /// <inheritdoc/>
    public sealed override async Task<int> ExecuteAsync(CommandContext context, TSettings settings, CancellationToken cancellationToken)
    {
        if (ExecuteOffline(settings) is { } offlineResult)
        {
            return offlineResult;
        }

        var format = settings.ResolveOutputFormat();
        if (GetConfirmationPrompt(settings) is { } confirmationPrompt &&
            ConfirmationHelper.ConfirmOrExit(settings, confirmationPrompt, format) is { } confirmationExitCode)
        {
            return ResolveConfirmationExitCode(confirmationExitCode);
        }

        string resolvedConnectionString;
        ChronicleConnectionString connectionString;
        try
        {
            resolvedConnectionString = settings.ResolveConnectionString();
            if (settings.Debug)
            {
                WriteDebugInfo(settings, resolvedConnectionString);
            }

            connectionString = new ChronicleConnectionString(resolvedConnectionString);
        }
        catch (LoginSessionExpired ex)
        {
            if (!settings.LoginExpiredReported)
            {
                ReportFailure(format, "Login expired", ex.Message, ExitCodes.AuthenticationErrorCode);
            }

            return ExitCodes.AuthenticationError;
        }
        catch (Exception ex) when (ex is InvalidServerAddress or MissingServerAddress or InvalidUserInfo or FormatException or ArgumentException or OverflowException or JsonException)
        {
            if (!settings.ConnectionResolutionReported)
            {
                var (message, hint) = DescribeConnectionResolutionError(ex);
                ReportFailure(format, message, hint, ExitCodes.ValidationErrorCode);
            }

            return ExitCodes.ValidationError;
        }

        var tokenRefreshAttempted = false;
        while (true)
        {
            try
            {
                return await ExecuteConnectedAsync(connectionString, settings, format, cancellationToken);
            }
            catch (LoginSessionExpired ex)
            {
                ReportFailure(format, "Login expired", ex.Message, ExitCodes.AuthenticationErrorCode);
                return ExitCodes.AuthenticationError;
            }
            catch (RpcException ex) when (ex.IsHttpUnauthorized() && IsStoredLoginToken(settings, resolvedConnectionString))
            {
                ReportFailure(format, "Login rejected", "The server rejected the stored login token. Run 'cratis chronicle login' again.", ExitCodes.AuthenticationErrorCode);
                return ExitCodes.AuthenticationError;
            }
            catch (RpcException ex) when (!tokenRefreshAttempted && ex.IsHttpUnauthorized())
            {
                // Cached token was rejected — clear it and retry once with a fresh token.
                tokenRefreshAttempted = true;
                var config = CliConfiguration.Load();
                CliChronicleConnection.ClearTokenCache(connectionString, config.ActiveContextName);
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Unauthenticated)
            {
                var storedToken = IsStoredLoginToken(settings, resolvedConnectionString);
                ReportFailure(
                    format,
                    storedToken ? "Login rejected" : "Authentication failed",
                    storedToken
                        ? "The server rejected the stored login token. Run 'cratis chronicle login' again."
                        : "The server did not accept the credentials. Check them, or run 'cratis chronicle login' to sign in.",
                    ExitCodes.AuthenticationErrorCode);
                return ExitCodes.AuthenticationError;
            }
            catch (RpcException ex) when (NeedsAdministrator(settings) && AdministratorRequired.IsDenial(ex))
            {
                ReportFailure(format, $"Server error: {ex.Status.Detail}", AdministratorRequired.Hint, ExitCodes.ServerErrorCode);
                return ExitCodes.ServerError;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Unavailable || IsNetworkException(ex.InnerException))
            {
                ReportFailure(format, CliDefaults.CannotConnectMessage, BuildConnectionHint(format, settings, resolvedConnectionString), ExitCodes.ConnectionErrorCode);
                return ExitCodes.ConnectionError;
            }
            catch (RpcException ex) when (ex.Status.Detail.Contains("disposed", StringComparison.OrdinalIgnoreCase))
            {
                ReportFailure(format, "Server error", $"{ex.Status.Detail}", ExitCodes.ServerErrorCode);
                return ExitCodes.ServerError;
            }
            catch (RpcException ex)
            {
                ReportFailure(format, $"Server error: {ex.Status.Detail}", errorCode: ExitCodes.ServerErrorCode);
                return ExitCodes.ServerError;
            }
            catch (ObjectDisposedException)
            {
                ReportFailure(format, CliDefaults.CannotConnectMessage, BuildConnectionHint(format, settings, resolvedConnectionString), ExitCodes.ConnectionErrorCode);
                return ExitCodes.ConnectionError;
            }
            catch (HttpRequestException ex)
            {
                var message = ex.InnerException is SocketException
                    ? $"Connection refused ({ChronicleDiagnosticAddress.Format(resolvedConnectionString)})"
                    : ex.Message;
                ReportFailure(format, message, BuildConnectionHint(format, settings, resolvedConnectionString), ExitCodes.ConnectionErrorCode);
                return ExitCodes.ConnectionError;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ReportFailure(format, ex.Message, errorCode: ExitCodes.ServerErrorCode);
                return ExitCodes.ServerError;
            }
        }
    }

    internal static void ReportConnectionResolutionError(string format, Exception ex)
    {
        var (message, hint) = DescribeConnectionResolutionError(ex);
        OutputFormatter.WriteError(format, message, hint, ExitCodes.ValidationErrorCode);
    }

    /// <summary>
    /// Surfaces a server-side failure carried by a <see cref="CommandResult"/>, or reports success.
    /// </summary>
    /// <remarks>
    /// Chronicle 18 command (write) RPCs report server-side failures through the returned
    /// <see cref="CommandResult"/> instead of throwing an <see cref="RpcException"/> as pre-18 kernels did.
    /// A call such as performing a recommendation that does not exist no longer surfaces an
    /// <see cref="RpcException"/> to the connection-level handler — the command itself has to inspect the
    /// result or a failure is silently reported as success. This inspects the result and, on failure, writes the
    /// authorization or validation message to the error stream; exception text is replaced by a fixed message and the correlation ID.
    /// It then returns <see cref="ExitCodes.ServerError"/>. On success it returns <see langword="null"/> so the caller can continue with its normal success path.
    /// </remarks>
    /// <param name="result">The command result returned by the Chronicle server.</param>
    /// <param name="format">The resolved output format.</param>
    /// <returns><see cref="ExitCodes.ServerError"/> when the server reported a failure, otherwise <see langword="null"/>.</returns>
    protected static int? HandleCommandResult(CommandResult result, string format) =>
        HandleCommandResult(result, format, false);

    /// <summary>
    /// Surfaces a server-side failure carried by a <see cref="CommandResult"/>, adding the administrator hint when the command needs one and was not authorized.
    /// </summary>
    /// <param name="result">The command result returned by the Chronicle server.</param>
    /// <param name="format">The resolved output format.</param>
    /// <param name="requiresAdministrator">Whether the command is administrator-only.</param>
    /// <returns><see cref="ExitCodes.ServerError"/> when the server reported a failure, otherwise <see langword="null"/>.</returns>
    protected static int? HandleCommandResult(CommandResult result, string format, bool requiresAdministrator)
    {
        if (result.IsSuccess)
        {
            return null;
        }

        return ReportFailedCommand(format, requiresAdministrator, result.IsAuthorized, result.CorrelationId, result.ExceptionMessages, result.AuthorizationFailureReason, result.ValidationResults.Select(_ => _.Message));
    }

    /// <summary>
    /// Surfaces a server-side failure carried by a <see cref="QueryResult{TData}"/>, or reports success.
    /// </summary>
    /// <remarks>
    /// The failure is reported with a fixed message and the correlation ID only; the server's exception and validation
    /// text is not shown, and the failed result's data is never read.
    /// </remarks>
    /// <typeparam name="TData">The type of the data the query returns.</typeparam>
    /// <param name="result">The query result returned by the Chronicle server.</param>
    /// <param name="format">The resolved output format.</param>
    /// <param name="requiresAdministrator">Whether the query is administrator-only.</param>
    /// <returns><see cref="ExitCodes.ServerError"/> when the server reported a failure, otherwise <see langword="null"/>.</returns>
    protected static int? HandleQueryResult<TData>(QueryResult<TData> result, string format, bool requiresAdministrator)
    {
        if (result.IsSuccess)
        {
            return null;
        }

        var message = WithCorrelationId("Server error: The Chronicle server could not complete the query.", result.CorrelationId);
        OutputFormatter.WriteError(format, message, AdministratorRequired.HintFor(requiresAdministrator, result.IsAuthorized), ExitCodes.ServerErrorCode);
        return ExitCodes.ServerError;
    }

    /// <summary>
    /// Surfaces a server-side failure carried by a typed <see cref="CommandResult{TResponse}"/>, or reports success.
    /// </summary>
    /// <typeparam name="TResponse">The type of the response the command returns.</typeparam>
    /// <param name="result">The command result returned by the Chronicle server.</param>
    /// <param name="format">The resolved output format.</param>
    /// <returns><see cref="ExitCodes.ServerError"/> when the server reported a failure, otherwise <see langword="null"/>.</returns>
    protected static int? HandleCommandResult<TResponse>(CommandResult<TResponse> result, string format) =>
        HandleCommandResult(result, format, false);

    /// <summary>
    /// Surfaces a server-side failure carried by a typed <see cref="CommandResult{TResponse}"/>, adding the administrator hint when the command needs one and was not authorized.
    /// </summary>
    /// <typeparam name="TResponse">The type of the response the command returns.</typeparam>
    /// <param name="result">The command result returned by the Chronicle server.</param>
    /// <param name="format">The resolved output format.</param>
    /// <param name="requiresAdministrator">Whether the command is administrator-only.</param>
    /// <returns><see cref="ExitCodes.ServerError"/> when the server reported a failure, otherwise <see langword="null"/>.</returns>
    protected static int? HandleCommandResult<TResponse>(CommandResult<TResponse> result, string format, bool requiresAdministrator)
    {
        if (result.IsSuccess)
        {
            return null;
        }

        return ReportFailedCommand(format, requiresAdministrator, result.IsAuthorized, result.CorrelationId, result.ExceptionMessages, result.AuthorizationFailureReason, result.ValidationResults.Select(_ => _.Message));
    }

    /// <summary>
    /// Connects to the Chronicle server and runs the command against it.
    /// </summary>
    /// <param name="connectionString">The resolved connection string.</param>
    /// <param name="settings">The command settings.</param>
    /// <param name="format">The resolved output format.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The exit code.</returns>
    /// <remarks>
    /// Failures thrown from here are mapped and reported by <see cref="ExecuteAsync"/>.
    /// The default connects, runs <see cref="ExecuteCommandAsync"/> and disposes the connection.
    /// </remarks>
    protected virtual async Task<int> ExecuteConnectedAsync(ChronicleConnectionString connectionString, TSettings settings, string format, CancellationToken cancellationToken)
    {
        using var client = await CliChronicleConnection.Connect(connectionString, cancellationToken);

        int exitCode;
        var sw = settings.Debug ? Stopwatch.StartNew() : null;

        if (string.Equals(format, OutputFormats.Table, StringComparison.Ordinal) && UseStatusSpinner)
        {
            exitCode = await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .SpinnerStyle(new Style(OutputFormatter.Accent))
                .StartAsync("Connecting...", async _ =>
                    await ExecuteCommandAsync(client.Services, settings, format));
        }
        else
        {
            exitCode = await ExecuteCommandAsync(client.Services, settings, format);
        }

        if (sw is not null)
        {
            sw.Stop();
            await Console.Error.WriteLineAsync($"[debug] command completed in {sw.ElapsedMilliseconds}ms, exit code {exitCode}");
        }

        return exitCode;
    }

    /// <summary>
    /// Reports a failure that ended the command before or while talking to the server.
    /// </summary>
    /// <param name="format">The resolved output format.</param>
    /// <param name="error">The error message.</param>
    /// <param name="suggestion">An optional hint for resolving the failure.</param>
    /// <param name="errorCode">The machine-parseable error code.</param>
    /// <remarks>The default writes the standard error. Override to report in the command's own shape; the exit code is not affected.</remarks>
    protected virtual void ReportFailure(string format, string error, string? suggestion = null, string? errorCode = null) =>
        OutputFormatter.WriteError(format, error, suggestion, errorCode);

    /// <summary>
    /// Gets the destructive-operation confirmation prompt, or <see langword="null"/> when the command does not require confirmation.
    /// Confirmation is evaluated before connection setup so a declined or unavailable prompt cannot contact Chronicle or load connection credentials.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <returns>The confirmation prompt, or <see langword="null"/>.</returns>
    protected virtual string? GetConfirmationPrompt(TSettings settings) => null;

    /// <summary>
    /// Resolves the exit code when confirmation ends the command.
    /// </summary>
    /// <param name="exitCode">The confirmation exit code.</param>
    /// <returns>The command exit code.</returns>
    protected virtual int ResolveConfirmationExitCode(int exitCode) => exitCode;

    /// <summary>
    /// Handles an offline request before any Chronicle settings, credentials, or connection are resolved.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <returns>An exit code when handled locally; otherwise <see langword="null"/>.</returns>
    protected virtual int? ExecuteOffline(TSettings settings) => null;

    /// <summary>
    /// Executes the command logic with gRPC services.
    /// </summary>
    /// <param name="services">The gRPC service proxies.</param>
    /// <param name="settings">The command settings.</param>
    /// <param name="format">The resolved output format.</param>
    /// <returns>The exit code.</returns>
    protected abstract Task<int> ExecuteCommandAsync(IServices services, TSettings settings, string format);

    static (string Message, string Hint) DescribeConnectionResolutionError(Exception ex) =>
        ex is JsonException or IOException or UnauthorizedAccessException
            ? ("Invalid CLI configuration", "Check the active CLI configuration file.")
            : ("Invalid Chronicle server connection string", "Check the active context and --server value.");

    static int ReportFailedCommand(string format, bool requiresAdministrator, bool isAuthorized, Guid correlationId, IEnumerable<string> exceptionMessages, string? authorizationFailure, IEnumerable<string> validationMessages)
    {
        var message = exceptionMessages.Any()
            ? WithCorrelationId("Server error: The Chronicle server could not complete the command.", correlationId)
            : $"Server error: {DescribeFailure(authorizationFailure, validationMessages)}";
        OutputFormatter.WriteError(format, message, AdministratorRequired.HintFor(requiresAdministrator, isAuthorized), ExitCodes.ServerErrorCode);
        return ExitCodes.ServerError;
    }

    static string WithCorrelationId(string failure, Guid correlationId) =>
        correlationId == Guid.Empty ? failure : $"{failure} Correlation ID: {correlationId}.";

    static string DescribeFailure(string? authorizationFailure, IEnumerable<string> validationMessages)
    {
        if (authorizationFailure is { Length: > 0 })
        {
            return authorizationFailure;
        }

        var validations = validationMessages.ToArray();
        return validations.Length > 0 ? string.Join("; ", validations) : "The server rejected the operation";
    }

    static bool IsStoredLoginToken(ChronicleSettings settings, string? resolvedConnectionString)
    {
        var ctx = CliConfiguration.Load().GetCurrentContext();
        return !string.IsNullOrWhiteSpace(ctx.LoggedInUser) &&
               !string.IsNullOrWhiteSpace(ctx.AccessToken) &&
               ChronicleSettings.LoginMatches(settings.ResolveServer(), ctx) &&
               resolvedConnectionString is not null &&
               string.Equals(new ChronicleConnectionString(resolvedConnectionString).ApiKey, ctx.AccessToken, StringComparison.Ordinal);
    }

    static void WriteDebugInfo(ChronicleSettings settings, string connectionString)
    {
        var configPath = CliConfiguration.GetConfigPath();
        var config = CliConfiguration.Load();

        Console.Error.WriteLine($"[debug] config:       {configPath}");
        Console.Error.WriteLine($"[debug] context:      {config.ActiveContextName}");
        Console.Error.WriteLine($"[debug] server:       {ChronicleDiagnosticAddress.Format(connectionString)}");
        Console.Error.WriteLine($"[debug] output:       {settings.ResolveOutputFormat()}");

        if (settings is EventStoreSettings ess)
        {
            var eventStore = ess.ResolveEventStoreWithSource();
            var @namespace = ess.ResolveNamespaceWithSource();
            Console.Error.WriteLine($"[debug] event-store:  {eventStore.Value} ({DescribeSource(eventStore.Source)})");
            Console.Error.WriteLine($"[debug] namespace:    {@namespace.Value} ({DescribeSource(@namespace.Source)})");
        }
    }

    static string DescribeSource(SettingSource source) =>
        source switch
        {
            SettingSource.Option => "from option",
            SettingSource.Context => "from context",
            _ => "built-in default"
        };

    static string BuildConnectionHint(string format, ChronicleSettings settings, string connectionString)
    {
        // In JSON/machine-readable formats only include the minimal connection info, not multi-line hints.
        connectionString = ChronicleDiagnosticAddress.Format(connectionString);
        if (string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) ||
            string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal))
        {
            return $"Verify the server is running and reachable. Connection: {connectionString}";
        }

        var config = CliConfiguration.Load();
        var contextName = config.ActiveContextName;

        return $"Context: {contextName} → {connectionString}\n" +
               "To update: cratis context set-value server <new-url>\n" +
               "To create a new context: cratis context create <name> --server <url>";
    }

    static bool IsNetworkException(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is HttpRequestException or SocketException)
            {
                return true;
            }

            ex = ex.InnerException;
        }

        return false;
    }

    bool NeedsAdministrator(TSettings settings) =>
        RequiresAdministrator ||
        (settings is EventStoreSettings eventStoreSettings &&
         string.Equals(eventStoreSettings.ResolveEventStore(), "system", StringComparison.OrdinalIgnoreCase));
}
