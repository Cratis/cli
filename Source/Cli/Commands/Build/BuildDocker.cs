// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Text.Json;

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// Runs <c language="csharp">cratis build run</c> inside a builder image, handing the builder credential over standard input only.
/// </summary>
public static class BuildDocker
{
    /// <summary>The folder the project is mounted at inside the image.</summary>
    public const string Workspace = "/workspace";

    /// <summary>The variables that carry the builder's connection into the container.</summary>
    public static readonly IReadOnlyList<string> ConnectionVariables =
    [
        StudioConnection.UrlVariable,
        StudioConnection.OrganizationVariable,
        StudioConnection.BuilderIdVariable
    ];

    /// <summary>The variables an agent signs in with, passed through when they are set so an agent in the container is as signed in as one outside it.</summary>
    public static readonly IReadOnlyList<string> AgentVariables =
    [
        "ANTHROPIC_API_KEY",
        "CLAUDE_CODE_OAUTH_TOKEN",
        "OPENAI_API_KEY",
        "GEMINI_API_KEY",
        "GITHUB_TOKEN",
        "GH_TOKEN"
    ];

    internal const string DockerCouldNotStart = "Docker could not be started. Install Docker, or leave out --docker.";

    const string HandoffLabel = "io.cratis.builder.handoff";
    const string ImageIdentityFormat = "{{json .}}";
    const string HandoffFormat = "{{if .Descriptor}}{{.Descriptor.MediaType}} {{.Descriptor.Digest}} {{end}}{{ index .Config.Labels \"" + HandoffLabel + "\" }}";

    static readonly SearchValues<char> _hexDigits = SearchValues.Create("0123456789abcdef");

    internal delegate Task<BuildProcessResult> DockerProcess(ProcessStartInfo start, string? input, Action<string>? onLine, CancellationToken cancellationToken);

    /// <summary>
    /// Gets the arguments that start the builder in the image.
    /// </summary>
    /// <param name="settings">What was asked for.</param>
    /// <param name="project">The project folder on this machine.</param>
    /// <param name="image">The image to run.</param>
    /// <param name="present">Tells whether an environment variable is set on this machine.</param>
    /// <param name="home">The home folder, for Git's configuration.</param>
    /// <param name="user">The user and group to run as, or <see langword="null"/> to leave the image's own.</param>
    /// <returns>The arguments after <c language="csharp">docker</c>.</returns>
    public static IReadOnlyList<string> Arguments(BuildRunSettings settings, string project, string image, Func<string, bool> present, string home, string? user) =>
        ["run", "--rm", .. ContainerArguments(settings, project, image, present, home, user)];

    /// <summary>
    /// Gets the Git configuration the container needs, as environment variables: the mounted project is trusted, and an HTTPS push
    /// to GitHub signs in with the token the host passes through, so a builder in a container can push as one outside it can.
    /// </summary>
    /// <param name="present">Tells whether an environment variable is set on this machine.</param>
    /// <returns>The arguments that set it.</returns>
    public static IReadOnlyList<string> GitConfiguration(Func<string, bool> present)
    {
        var entries = new List<(string Key, string Value)> { ("safe.directory", Workspace) };
        string? token = null;
        if (present("GITHUB_TOKEN")) token = "GITHUB_TOKEN";
        else if (present("GH_TOKEN")) token = "GH_TOKEN";

        if (token is not null)
        {
            // The helper reads the token from the container's environment when Git asks, so the value is never written to a file or a command line.
            entries.Add(("credential.https://github.com.helper", $"!f() {{ test \"$1\" = get && echo username=x-access-token && echo \"password=${token}\"; }}; f"));
        }

        var arguments = new List<string> { "-e", $"GIT_CONFIG_COUNT={entries.Count}" };
        for (var index = 0; index < entries.Count; index++)
        {
            arguments.AddRange(["-e", $"GIT_CONFIG_KEY_{index}={entries[index].Key}", "-e", $"GIT_CONFIG_VALUE_{index}={entries[index].Value}"]);
        }

        return arguments;
    }

    /// <summary>
    /// Gets the command the builder runs inside the image: the same <c language="csharp">cratis build run</c>, aimed at the mounted project.
    /// </summary>
    /// <param name="settings">What was asked for.</param>
    /// <returns>The arguments after <c language="csharp">cratis</c>.</returns>
    public static IReadOnlyList<string> Inner(BuildRunSettings settings)
    {
        var arguments = new List<string> { "build", "run", "--project", Workspace };
        void Option(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) arguments.AddRange([name, value]);
        }

        Option("--agent", settings.Agent);
        Option("--agent-command", settings.AgentCommand);
        Option("--exec", settings.Exec);
        Option("--level", settings.Level);
        Option("--target", settings.Target);
        Option("--ai", settings.Ai);
        foreach (var verify in settings.Verify) Option("--verify", verify);
        if (settings.Once) arguments.Add("--once");
        if (settings.NoPush) arguments.Add("--no-push");
        if (settings.NoGuidance) arguments.Add("--no-guidance");
        return arguments;
    }

    internal static async Task<int> Run(BuildRunSettings settings, BuilderImageChoice choice, StudioConfiguration configuration, string token, Action<string> log, CancellationToken cancellationToken, DockerProcess? execute = null, string? defaultPlatform = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(token) || token.AsSpan().IndexOfAny('\r', '\n') >= 0) throw new StudioNotConnected("The builder credential must be a single line for Docker handoff.");

        execute ??= (start, input, onLine, cancel) => BuildProcess.Execute(start, input, onLine, cancel, preserveOutput: onLine is null);
        string Redact(string line) => line.Replace(token, BuildRedaction.Mask, StringComparison.Ordinal);
        void Log(string line) => log(Redact(line));

        var image = await VerifiedImage(choice, settings.Image is { } requested && BuilderImage.HasVersion(requested), execute, Log, Redact(choice.Reference), defaultPlatform, cancellationToken);
        var user = OperatingSystem.IsWindows() ? null : $"{Environment.GetEnvironmentVariable("UID") ?? "1000"}:{Environment.GetEnvironmentVariable("GID") ?? "1000"}";
        var arguments = ContainerArguments(settings, settings.ProjectPath, image.Id, name => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), user);
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [StudioConnection.UrlVariable] = configuration.Url,
            [StudioConnection.OrganizationVariable] = configuration.Organization,
            [StudioConnection.BuilderIdVariable] = configuration.BuilderId!
        };
        Log($"Running the builder in {choice.Reference}.");
        var container = new BuilderDockerContainer(settings.ProjectPath, environment, execute, Log);
        return await container.Run(image, arguments, $"{token}\n", cancellationToken);
    }

    internal static bool IsFullId(ReadOnlySpan<char> id) => id.Length == 64 && id.IndexOfAnyExcept(_hexDigits) < 0;

    static List<string> ContainerArguments(BuildRunSettings settings, string project, string image, Func<string, bool> present, string home, string? user)
    {
        var arguments = new List<string> { "-i", "--pull=never" };
        if (user is not null) arguments.AddRange(["--user", user]);
        arguments.AddRange(["-v", $"{project}:{Workspace}", "-w", Workspace]);
        if (File.Exists(Path.Combine(home, ".gitconfig"))) arguments.AddRange(["-v", $"{Path.Combine(home, ".gitconfig")}:/etc/gitconfig:ro"]);
        arguments.AddRange(["-e", "HOME=/tmp", "-e", $"{BuilderBootstrap.HandoffVariable}={BuilderBootstrap.StdinVersion}"]);
        arguments.AddRange(GitConfiguration(present));
        foreach (var name in ConnectionVariables.Concat(AgentVariables.Where(present))) arguments.AddRange(["-e", name]);
        arguments.Add(image);
        arguments.AddRange(Inner(settings));
        return arguments;
    }

    static async Task<VerifiedBuilderImage> VerifiedImage(BuilderImageChoice choice, bool pinned, DockerProcess execute, Action<string> log, string displayImage, string? defaultPlatform, CancellationToken cancellationToken)
    {
        Task<BuildProcessResult> Docker(string[] arguments, Action<string>? onLine = null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return execute(BuildChildEnvironment.Start("docker", arguments, Directory.GetCurrentDirectory(), null), null, onLine, cancellationToken);
        }

        async Task Pull()
        {
            log($"Pulling {choice.Reference}.");
            var arguments = string.IsNullOrEmpty(defaultPlatform)
                ? new[] { "pull", "--", choice.Reference }
                : ["pull", "--platform", defaultPlatform, "--", choice.Reference];
            var pulled = await Docker(arguments, log);
            if (pulled.ExitCode == 127) throw new ArgumentException(DockerCouldNotStart);
            if (pulled.ExitCode != 0) throw new ArgumentException($"Docker could not pull {displayImage}.");
        }

        Task<BuildProcessResult> FindImage() => Docker(["image", "inspect", "--format", ImageIdentityFormat, "--", choice.Reference]);

        if (choice.NeedsPull) await Pull();
        var local = await FindImage();

        // Docker run used to pull a missing pinned image implicitly. Pull it before verification instead.
        if (pinned && IsMissingImage(local))
        {
            await Pull();
            local = await FindImage();
        }

        var (image, imagePlatform) = LocalImage(local, displayImage);
        var platform = string.IsNullOrEmpty(defaultPlatform) ? imagePlatform : defaultPlatform;
        if (platform == "/" || string.IsNullOrWhiteSpace(platform))
        {
            throw new ArgumentException($"Docker could not identify a local platform for builder image {displayImage}. Pull the desired platform and set DOCKER_DEFAULT_PLATFORM.");
        }

        // An ID may point to an index. Ask for the label and the selected manifest in the same platform-specific response.
        var inspected = await Docker(["image", "inspect", "--platform", platform, "--format", HandoffFormat, "--", image]);
        return new(image, platform, VerifiedManifest(inspected, displayImage));
    }

    static bool IsMissingImage(BuildProcessResult result) =>
        result.ExitCode == 1 && result.Error.StartsWith("Error response from daemon: No such image:", StringComparison.Ordinal);

    static (string Id, string? Platform) LocalImage(BuildProcessResult result, string displayImage)
    {
        if (result.ExitCode == 127) throw new ArgumentException(DockerCouldNotStart);
        if (result.ExitCode == 0 && ReadIdentity(result.Output) is { } identity) return identity;
        throw new ArgumentException($"Docker could not inspect builder image {displayImage}. Check that Docker is running and the image is available locally.");
    }

    static (string Id, string? Platform)? ReadIdentity(string output)
    {
        try
        {
            using var json = JsonDocument.Parse(output);
            var image = json.RootElement;
            if (image.ValueKind != JsonValueKind.Object) return null;
            if (ReadString(image, "Id") is not { } id || !IsDigest(id)) return null;

            var os = ReadString(image, "Os");
            var architecture = ReadString(image, "Architecture");
            if (string.IsNullOrWhiteSpace(os) || string.IsNullOrWhiteSpace(architecture)) return (id, null);

            var variant = ReadString(image, "Variant");
            return (id, string.IsNullOrEmpty(variant) ? $"{os}/{architecture}" : $"{os}/{architecture}/{variant}");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static string? ReadString(JsonElement image, string name) =>
        image.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    static string VerifiedManifest(BuildProcessResult result, string displayImage)
    {
        var parts = result.Output.Split(' ', 3);
        if (result.ExitCode == 0 && parts is [var mediaType, var digest, BuilderBootstrap.StdinVersion + "\n"] && IsManifest(mediaType, digest)) return digest;
        throw new ArgumentException($"Could not verify {HandoffLabel}={BuilderBootstrap.StdinVersion} on a single-platform manifest for builder image {displayImage}. Use a Docker engine and image store that report platform manifests. For a packaged image, run 'cratis update' or pull and select a newer tag. For a custom image, rebuild on a recent cratis/builder base, or set the label only if the image runs Cratis CLI 3.155.2 or newer.");
    }

    static bool IsManifest(string mediaType, string digest) =>
        IsDigest(digest) && (mediaType == "application/vnd.oci.image.manifest.v1+json" || mediaType == "application/vnd.docker.distribution.manifest.v2+json");

    static bool IsDigest(string image) =>
        image.StartsWith("sha256:", StringComparison.Ordinal) && IsFullId(image.AsSpan(7));

    internal sealed record VerifiedBuilderImage(string Id, string Platform, string Manifest);
}
