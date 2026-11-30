// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.Commands.Build;

/// <summary>Owns the stopped container, checks its selected manifest, and attaches the credential only when starting it.</summary>
/// <param name="project">The project working directory.</param>
/// <param name="environment">The connection settings excluding the token.</param>
/// <param name="execute">The Docker process runner.</param>
/// <param name="log">Logs output after redacting the builder token.</param>
internal sealed class BuilderDockerContainer(string project, IReadOnlyDictionary<string, string> environment, BuildDocker.DockerProcess execute, Action<string> log)
{
    const string OwnerLabel = "io.cratis.builder.launch";
    const string OwnerFormat = "{{.Id}} {{ index .Config.Labels \"" + OwnerLabel + "\" }}";
    const string ManifestFormat = "{{if .ImageManifestDescriptor}}{{.ImageManifestDescriptor.Digest}}{{end}}";

    internal async Task<int> Run(BuildDocker.VerifiedBuilderImage image, IReadOnlyList<string> arguments, string input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var owner = Guid.NewGuid().ToString("N");
        var name = $"cratis-builder-{owner}";
        string? id = null;
        try
        {
            // Let an in-flight create report its ID even if the user cancels. A separate deadline bounds this wait.
            id = await Create(image.Platform, arguments, name, owner);
            cancellationToken.ThrowIfCancellationRequested();
            var selected = await Docker(["container", "inspect", "--format", ManifestFormat, "--", id], cancellationToken);
            if (selected.ExitCode != 0 || selected.Output != $"{image.Manifest}\n")
            {
                throw new ArgumentException("Docker could not prove that the created builder container uses the verified image manifest. Use a Docker engine and image store that report platform manifests.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            return await Attach(id, input, cancellationToken);
        }
        finally
        {
            await RemoveOwnedContainer(id, name, owner);
        }
    }

    static string? OwnedId(string output, string owner)
    {
        // The name is only for discovery; remove by immutable ID and only after proving ownership.
        var parts = output.TrimEnd('\r', '\n').Split(' ', 2);
        return parts is [var id, var label] && label == owner && BuildDocker.IsFullId(id) ? id : null;
    }

    async Task<string> Create(string platform, IReadOnlyList<string> arguments, string name, string owner)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        BuildProcessResult created;
        try
        {
            created = await Docker(["create", "--name", name, "--label", $"{OwnerLabel}={owner}", "--platform", platform, .. arguments], deadline.Token);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            throw new ArgumentException("Docker timed out creating the builder container.");
        }

        if (created.ExitCode == 127) throw new ArgumentException(BuildDocker.DockerCouldNotStart);
        var id = created.Output.TrimEnd('\r', '\n');
        if (created.ExitCode != 0 || !BuildDocker.IsFullId(id)) throw new ArgumentException("Docker could not create the builder container for the verified platform.");
        return id;
    }

    async Task<int> Attach(string id, string input, CancellationToken cancellationToken)
    {
        var start = BuildChildEnvironment.Start("docker", ["start", "--attach", "--interactive", "--", id], project, null);
        start.StandardInputEncoding = new UTF8Encoding(false);
        try
        {
            // The inner CLI reads one line; the process runner closes stdin immediately afterwards.
            var result = await execute(start, input, log, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (result.ExitCode == 127) throw new ArgumentException(BuildDocker.DockerCouldNotStart);
            return result.ExitCode;
        }
        catch (IOException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new ArgumentException("Could not hand the builder credential to Docker over standard input.");
        }
    }

    async Task RemoveOwnedContainer(string? id, string name, string owner)
    {
        // Killing the attached Docker client alone does not stop the container. Never use the cancelled launch token here.
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var cancellationToken = deadline.Token;
        try
        {
            id ??= await FindOwnedContainer(name, owner, cancellationToken);
            if (id is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var removed = await Docker(["rm", "--force", "--volumes", "--", id], cancellationToken);
                if (removed.ExitCode == 0) return;
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            // Report cleanup failure without replacing the original cancellation or handoff failure.
        }

        log($"Docker could not confirm cleanup of builder container {name}. Check Docker for a leftover container with that name.");
    }

    async Task<string?> FindOwnedContainer(string name, string owner, CancellationToken cancellationToken)
    {
        // A create request can still register the container after its client has exited.
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var found = await Docker(["container", "inspect", "--format", OwnerFormat, "--", name], cancellationToken);
            if (found.ExitCode == 0) return OwnedId(found.Output, owner);
            if (found.ExitCode == 127) return null;

            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellationToken);
        }
    }

    Task<BuildProcessResult> Docker(string[] arguments, CancellationToken cancellationToken) =>
        execute(BuildChildEnvironment.Start("docker", arguments, project, environment), null, null, cancellationToken);
}
