// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.Verification.Frontend;

internal sealed class FrontendRuntimeCheck(INodeRunner runner, IFrontendHarness harness, TimeSpan timeout) : IExtensionRuntimeCheck
{
    const string Check = ExtensionVerifyCodes.FrontendCheck;
    const string Code = ExtensionVerifyCodes.FrontendNotRun;
    const string SupportedNode = "22.22.2 or later in 22.x, 24.15.0 or later in 24.x, or 26.0.0 and newer";

    public async Task<VerifyCheckResult> Run(ExtensionContract contract, string packageRoot, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (contract.Frontend is not { } frontend) return Failed("The contract names no frontend entry.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            using var workspace = new FrontendWorkspace();
            if (workspace.Root.Contains('*')) return Failed("The frontend workspace path cannot contain a Node.js permission wildcard.");
            var entry = await workspace.Stage(packageRoot, frontend, deadline.Token);
            return await RunInWorkspace(contract, entry, workspace.Root, deadline.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            return Failed($"The frontend check exceeded its {timeout.TotalSeconds:g}-second deadline.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception or ArgumentException or InvalidDataException or RegexMatchTimeoutException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Failed($"Could not run the frontend check: {exception.Message}");
        }
    }

    static VerifyCheckResult Interpret(NodeResult result)
    {
        if (result.ExitCode is null) return Skipped("Node.js not found");
        if (result.ExitCode != 0) return Failed($"The frontend harness exited with code {result.ExitCode}.");
        if (result.Truncated || FrontendResult.Read(result.Output) is not { } problems)
        {
            return Failed("The frontend harness did not return one valid, complete result.");
        }

        return problems.Count == 0 ? new(Check, VerifyStatus.Passed, []) : Failed([.. problems]);
    }

    static Version? ReadVersion(NodeResult result)
    {
        if (result.ExitCode != 0 || result.Truncated) return null;
        var value = result.Output.Trim();
        if (!value.StartsWith('v') || !Version.TryParse(value[1..], out var version)) return null;
        return version is { Build: >= 0, Revision: -1 } ? version : null;
    }

    static bool IsSupported(Version version) => version.Major switch
    {
        22 => version >= new Version(22, 22, 2),
        24 => version >= new Version(24, 15, 0),
        >= 26 => true,
        _ => false
    };

    static VerifyCheckResult Skipped(string message) => new(Check, VerifyStatus.Skipped, [new(Check, Code, VerifySeverity.Warning, message)]);

    static VerifyCheckResult Failed(params string[] messages) =>
        new(Check, VerifyStatus.Failed, [.. messages.Select(message => new VerifyDiagnostic(Check, Code, VerifySeverity.Error, message))]);

    async Task<VerifyCheckResult> RunInWorkspace(ExtensionContract contract, string entry, string workspace, CancellationToken cancellationToken)
    {
        var node = await runner.Run(["--version"], workspace, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (node.ExitCode is null) return Skipped("Node.js not found");
        if (ReadVersion(node) is not { } version)
        {
            return Failed("Could not determine the Node.js version.");
        }

        if (!IsSupported(version)) return Skipped($"Node.js {version} is unsupported; requires {SupportedNode}.");
        await harness.Extract(workspace, cancellationToken);
        var request = Path.Combine(workspace, "request.json");
        var components = contract.Components.Where(component => ExtensionVerifier.IsCodeKind(component.Kind))
            .Select(component => new { name = component.Name, kind = component.Kind, platforms = component.Platforms });

        // Resolve all three paths relative to Node's working directory, including on hosts where the temp path is an alias.
        var relativeEntry = Path.GetRelativePath(workspace, entry);
        await File.WriteAllTextAsync(request, JsonSerializer.Serialize(new { entry = relativeEntry, components }), cancellationToken);
        var result = await runner.Run(["--permission", "--allow-fs-read=.", "verify.mjs", "request.json"], workspace, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return Interpret(result);
    }
}
