// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Environments;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Cli.Extensions;
using Cratis.Environments;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Commands.Extension;

/// <summary>
/// Builds the extension service from command settings and turns its report into output and an exit code.
/// </summary>
public static class ExtensionCommandSupport
{
    /// <summary>
    /// Gets the exit code for a report: success, or the code of the most serious failure.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <returns>The exit code.</returns>
    public static int ExitCodeOf(ExtensionReport report)
    {
        var kinds = report.Outcomes.Where(outcome => outcome.Failure is not null).Select(outcome => outcome.Failure!.Value).ToArray();
        if (kinds.Length == 0) return ExitCodes.Success;
        if (kinds.Contains(ExtensionFailureKind.Unauthorized)) return ExitCodes.AuthenticationError;
        if (kinds.Contains(ExtensionFailureKind.Unreachable)) return ExitCodes.ConnectionError;
        return kinds.All(kind => kind == ExtensionFailureKind.Unresolvable) ? ExitCodes.NotFound : ExitCodes.ValidationError;
    }

    /// <summary>
    /// Runs an extension operation and writes its report.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <param name="operation">The operation.</param>
    /// <param name="render">Writes the report as plain text.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> Run(ExtensionSettings settings, Func<ExtensionRuntime, CancellationToken, Task<ExtensionReport>> operation, Action<ExtensionReport> render, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        try
        {
            var current = Directory.GetCurrentDirectory();
            var root = ScreenplayMcpRoot.Resolve(settings.Root, null, null, current, Environment.GetEnvironmentVariable) ?? current;
            var workspace = ExtensionWorkspace.Load(root);
            using var http = RegistryHttp.CreateClient();
            var (packages, registry) = await OpenPackages(settings, workspace.Root, http, cancellationToken);
            var report = await operation(new(workspace, new ExtensionService(packages, ExtensionCache.Default), registry), cancellationToken);
            OutputFormatter.WriteObject(format, report, render);
            return ExitCodeOf(report);
        }
        catch (ExtensionFailure failure)
        {
            OutputFormatter.WriteError(format, failure.Message, null, failure.Kind.ToString());
            return ExitCodeOf(new([new(failure.Reference, "failed", Failure: failure.Kind)], [], false));
        }
        catch (InvalidPassphraseException exception)
        {
            OutputFormatter.WriteError(format, exception.Message, null, ExitCodes.AuthenticationErrorCode);
            return ExitCodes.AuthenticationError;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or SecretNotAvailableException or EnvironmentException)
        {
            OutputFormatter.WriteError(format, exception.Message, null, ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }
    }

    /// <summary>
    /// Opens the places packages come from for a model root: the registries, a source if one was named, the vendored folder and the trust rules.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <param name="root">The model root.</param>
    /// <param name="http">The HTTP client the registries use.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The packages, and the registry client.</returns>
    public static Task<(ExtensionPackages Packages, RegistryHttp Registry)> OpenPackages(ExtensionSettings settings, string root, HttpClient http, CancellationToken cancellationToken) =>
        OpenPackages(settings, root, http, () => OpenEnvironment(settings), cancellationToken);

    /// <summary>
    /// Opens a package source from its option value.
    /// </summary>
    /// <param name="value">A folder, or <c language="csharp">oci://host/prefix</c>.</param>
    /// <param name="http">The registry client.</param>
    /// <returns>The source, or <see langword="null"/> when none was named.</returns>
    public static IExtensionRegistry? OpenSource(string? value, RegistryHttp http)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return OpenDestination(value, http) as IExtensionRegistry;
    }

    /// <summary>
    /// Opens a destination from its argument value.
    /// </summary>
    /// <param name="value">A folder, or <c language="csharp">oci://host/prefix</c>.</param>
    /// <param name="http">The registry client.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ExtensionFailure">The OCI location is not valid.</exception>
    public static IExtensionDestination OpenDestination(string value, RegistryHttp http)
    {
        if (value.StartsWith("oci://", StringComparison.OrdinalIgnoreCase)) return Mirror(value, http);
        if (value.Contains("://", StringComparison.Ordinal)) throw InvalidSource();
        return new VendoredExtensionStore(Path.GetFullPath(value));
    }

    /// <summary>
    /// Writes one outcome line.
    /// </summary>
    /// <param name="outcome">The outcome.</param>
    public static void WriteOutcome(ExtensionOutcome outcome) => WriteOutcome(Console.Out, outcome);

    internal static async Task<(ExtensionPackages Packages, RegistryHttp Registry)> OpenPackages(
        ExtensionSettings settings, string root, HttpClient http, Func<ProjectEnvironment?> openEnvironment, CancellationToken cancellationToken)
    {
        var environment = new Lazy<ProjectEnvironment?>(openEnvironment);
        var credentials = new ConfiguredRegistryCredentials(async (key, token) => environment.Value is { } open && open.GetEntry(key) is not null ? await open.GetValueAsync(key, token) : null);
        var registry = new RegistryHttp(http, credentials);
        var npm = environment.Value is { } configured && configured.GetEntry("extensions.npm.registry") is not null ? await configured.GetValueAsync("extensions.npm.registry", cancellationToken) : null;
        var origin = new RoutingExtensionRegistry(new OciExtensionRegistry(registry), new NpmExtensionRegistry(registry, npm ?? NpmExtensionRegistry.DefaultRegistry));
        var projectRoot = ExtensionWorkspace.ProjectRootOf(root);
        var prompt = settings is UpdateExtensionSettings && IsJson(settings.ResolveOutputFormat())
            ? new ConsolePublisherPrompt(Console.Error)
            : new ConsolePublisherPrompt();
        var trust = new ExtensionTrust(ExtensionAllowList.Load(projectRoot), projectRoot, prompt);
        return (new ExtensionPackages(origin, OpenSource(settings.Source, registry), new VendoredExtensionStore(Path.Combine(root, ExtensionContractResolver.VendorFolder)), trust), registry);
    }

    internal static bool IsJson(string format) =>
        string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.JsonQuiet, StringComparison.Ordinal);

    internal static void WriteOutcome(TextWriter output, ExtensionOutcome outcome)
    {
        var detail = outcome.Failure is null ? $"{outcome.Version} {outcome.Digest}".Trim() : $"{outcome.Failure}: {outcome.Message}";
        output.WriteLine($"{outcome.Status,-10} {outcome.Reference} {detail}".TrimEnd());
    }

    static OciExtensionRegistry Mirror(string value, RegistryHttp http)
    {
        if (!ExtensionAddresses.TryRegistrySource(value, out var uri))
        {
            throw InvalidSource();
        }

        return new(http, uri.AbsolutePath.Trim('/'), uri.Authority);
    }

    static ExtensionFailure InvalidSource() => new(ExtensionFailureKind.Mismatched, "extension source", "An extension source must be a folder or an OCI location without credentials or URL options.");

    static ProjectEnvironment? OpenEnvironment(ExtensionSettings settings)
    {
        try
        {
            return EnvironmentCommandSupport.Open(settings, EnvironmentCommandSupport.Project());
        }
        catch (EnvironmentNotFoundException)
        {
            return null;
        }
    }
}
