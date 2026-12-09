// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.RegularExpressions;
using Cratis.Stage.Contracts.Rendering;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Describes the Stage Docker container the run command launches and builds its invocation arguments.
/// </summary>
public static class StageContainer
{
    /// <summary>
    /// The Docker image name for the Stage sandbox.
    /// </summary>
    public const string Image = "cratis/stage";

    /// <summary>
    /// The tag used when the Stage version cannot be established.
    /// </summary>
    public const string FallbackTag = "latest";

    /// <summary>
    /// The port the Stage API listens on inside the container.
    /// </summary>
    public const int ApiPort = 9090;

    /// <summary>
    /// The port the bundled Chronicle kernel serves the Chronicle Workbench on inside the container.
    /// </summary>
    public const int WorkbenchPort = 35000;

    /// <summary>
    /// The path inside the container the folder of Screenplay files is mounted at.
    /// </summary>
    public const string MountPath = "/eventmodel";

    /// <summary>
    /// The path inside the container a single Screenplay file is mounted at, and handed to the Stage as its input.
    /// </summary>
    public const string FileMountPath = "/eventmodel/input.play";

    /// <summary>
    /// The prefix of the name the container is given, so a running sandbox is recognizable in <c language="csharp">docker ps</c>
    /// and can be stopped by name.
    /// </summary>
    public const string NamePrefix = "cratis-stage-";

    /// <summary>
    /// The label that ties a container to the start that created it.
    /// </summary>
    public const string OperationLabel = "cratis.stage.operation";

    /// <summary>
    /// The tag used when none is asked for: the Stage release this CLI renders with.
    /// </summary>
    /// <remarks>
    /// The CLI plans artifacts with a specific version of the Stage rendering packages, and the container is
    /// what reads them. Defaulting to <c language="csharp">latest</c> pairs a known renderer with whatever was published most
    /// recently, so the pair drifts apart on somebody else's release rather than on an upgrade here - and the
    /// symptom arrives at a user who changed nothing.
    /// <para>
    /// Every Stage release publishes an exact tag, so the version the renderer came from is always a tag that
    /// exists. <c language="csharp">--tag</c> still overrides it, which is how a newer or older sandbox is tried on purpose.
    /// </para>
    /// </remarks>
    public static string DefaultTag { get; } = ResolveDefaultTag();

    /// <summary>
    /// Generates a unique name for a container, so several sandboxes can run side by side.
    /// </summary>
    /// <returns>The container name.</returns>
    public static string GenerateName() => $"{NamePrefix}{Guid.NewGuid():N}"[..(NamePrefix.Length + 8)];

    /// <summary>
    /// Builds the argument list for <c language="csharp">docker run</c> that launches the Stage container with the given
    /// folder mounted read-only and the Stage API and Chronicle Workbench published on the host.
    /// </summary>
    /// <param name="path">The absolute path to the folder of Screenplay files to mount.</param>
    /// <param name="tag">The image tag to run.</param>
    /// <param name="hostPort">The host port to publish the Stage API on.</param>
    /// <param name="workbenchHostPort">The host port to publish the Chronicle Workbench on.</param>
    /// <param name="name">The name to give the container.</param>
    /// <param name="packages">The approved custom packages to hand the Stage, or null for the packages it ships.</param>
    /// <param name="engine">The selected runtime engine. Defaults to semantic.</param>
    /// <param name="sampleDataFile">An optional generated seed file mounted beside the original model.</param>
    /// <param name="runtime">How the Stage is joined to the other services of a run, or null to run it on its own.</param>
    /// <param name="extensionArguments">The arguments that hand the Stage its extensions (<see cref="StageExtensions.BuildArguments"/>), or null for a model without any.</param>
    /// <param name="detached">True to start the container in the background (<c language="csharp">-d</c>), so Docker returns once it is created.</param>
    /// <param name="stageSettings">Explicit settings relative to the Stage section, or null for the defaults.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildRunArguments(string path, string tag, int hostPort, int workbenchHostPort, string name, StagePackageMounts? packages = null, string engine = "semantic", string? sampleDataFile = null, StageRuntimeOptions? runtime = null, IReadOnlyList<string>? extensionArguments = null, bool detached = false, IReadOnlyList<string>? stageSettings = null) =>
        BuildRunArguments(new(path, tag, hostPort, workbenchHostPort, name, packages, engine, sampleDataFile, runtime, extensionArguments, detached, stageSettings));

    /// <summary>
    /// Builds the argument list for <c language="csharp">docker run</c> that launches the Stage container with only the
    /// given Screenplay file mounted read-only, and the Stage API and Chronicle Workbench published on the host.
    /// </summary>
    /// <param name="path">The absolute path to the Screenplay file to mount.</param>
    /// <param name="tag">The image tag to run.</param>
    /// <param name="hostPort">The host port to publish the Stage API on.</param>
    /// <param name="workbenchHostPort">The host port to publish the Chronicle Workbench on.</param>
    /// <param name="name">The name to give the container.</param>
    /// <param name="packages">The approved custom packages to hand the Stage, or null for the packages it ships.</param>
    /// <param name="engine">The selected runtime engine. Defaults to semantic.</param>
    /// <param name="sampleDataFile">An optional generated seed file mounted beside the original model.</param>
    /// <param name="runtime">How the Stage is joined to the other services of a run, or null to run it on its own.</param>
    /// <param name="extensionArguments">The arguments that hand the Stage its extensions (<see cref="StageExtensions.BuildArguments"/>), or null for a model without any.</param>
    /// <param name="detached">True to start the container in the background (<c language="csharp">-d</c>), so Docker returns once it is created.</param>
    /// <param name="stageSettings">Explicit settings relative to the Stage section, or null for the defaults.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    /// <remarks>
    /// The file is mounted at a fixed path rather than its own name. Without a seed file, that path is passed after
    /// the image as the Stage's input. With seeds, the Stage compiles their common parent folder instead.
    /// The folder the file sits in is never mounted, so sibling files stay out of the container.
    /// </remarks>
    public static IReadOnlyList<string> BuildRunArgumentsForFile(string path, string tag, int hostPort, int workbenchHostPort, string name, StagePackageMounts? packages = null, string engine = "semantic", string? sampleDataFile = null, StageRuntimeOptions? runtime = null, IReadOnlyList<string>? extensionArguments = null, bool detached = false, IReadOnlyList<string>? stageSettings = null) =>
        BuildRunArgumentsForFile(new(path, tag, hostPort, workbenchHostPort, name, packages, engine, sampleDataFile, runtime, extensionArguments, detached, stageSettings));

    /// <summary>
    /// Builds the argument list for following the output of a container by name.
    /// </summary>
    /// <param name="name">The name of the container.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildLogsArguments(string name) => ["logs", "-f", name];

    /// <summary>
    /// Builds the argument list for listing the names of the running sandboxes.
    /// </summary>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildListArguments() =>
        ["ps", "--filter", $"name=^{NamePrefix}", "--format", "{{.Names}}"];

    /// <summary>
    /// Builds the argument list for stopping a running container by name.
    /// </summary>
    /// <param name="name">The name of the container to stop.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildStopArguments(string name) => ["stop", name];

    /// <summary>
    /// Builds the argument list for asking Docker whether the container is still running.
    /// </summary>
    /// <param name="name">The name of the container to ask about.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    /// <remarks>
    /// The name is anchored so a container whose name merely contains this one cannot answer for it.
    /// </remarks>
    public static IReadOnlyList<string> BuildIsRunningArguments(string name) =>
        ["ps", "--quiet", "--filter", $"name=^{name}$"];

    /// <summary>
    /// Reads Docker's answer to <see cref="BuildIsRunningArguments"/>.
    /// </summary>
    /// <param name="output">What Docker wrote.</param>
    /// <returns>True when the container is still running.</returns>
    /// <remarks>
    /// An id means it is up; nothing at all means it is gone. Asking Docker is the only thing that actually
    /// answers the question - the Docker client this CLI started is a different process from the container it
    /// asked for, and it can exit while the container keeps running.
    /// </remarks>
    public static bool IsRunningFrom(string output) => !string.IsNullOrWhiteSpace(output);

    /// <summary>
    /// Builds the argument list for stopping and removing one container by its identifier.
    /// </summary>
    /// <param name="id">The identifier of the container.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildRemoveArguments(string id) => ["rm", "-f", id];

    /// <summary>
    /// Builds the argument list for asking Docker whether a container exists in any state, by identifier.
    /// </summary>
    /// <param name="id">The identifier of the container.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildExistsArguments(string id) =>
        ["ps", "-a", "--quiet", "--no-trunc", "--filter", $"id={id}"];

    /// <summary>
    /// Builds the argument list for finding the containers created by one start, by the label it was given.
    /// </summary>
    /// <param name="operation">The identifier of the start.</param>
    /// <returns>The ordered argument list to pass to the <c language="csharp">docker</c> executable.</returns>
    public static IReadOnlyList<string> BuildFindByOperationArguments(string operation) =>
        ["ps", "-a", "--quiet", "--no-trunc", "--filter", $"label={OperationLabel}={operation}"];

    internal static IReadOnlyList<string> BuildExistsByNameArguments(string name) =>
        ["ps", "-a", "--quiet", "--filter", $"name=^/?{Regex.Escape(name)}$"];

    internal static IReadOnlyList<string> BuildRestartCandidatesArguments() =>
        ["ps", "--no-trunc", "--filter", $"name={NamePrefix}", "--format", $"{{{{.Names}}}}\t{{{{.ID}}}}\t{{{{json (.Label \"{OperationLabel}\")}}}}\t{{{{.Image}}}}\t{{{{.Ports}}}}"];

    internal static IReadOnlyList<string> BuildModelSourceArguments(string name, bool encode = false) =>
    [
        "inspect", "--type", "container", "--format",
        "{{range .Mounts}}{{if and (eq .Type \"bind\") (or " +
        $"(eq .Destination \"{MountPath}\") (eq .Destination \"{FileMountPath}\") " +
        $"(eq .Destination \"{MountPath}/model\") (eq .Destination \"{MountPath}/model/input.play\")" +
        ")}}" + (encode ? "{{json .Source}}{{println}}" : "{{.Source}}") + "{{end}}{{end}}",
        name
    ];

    internal static IReadOnlyList<string> BuildRunArguments(StageRunOptions options) =>
        BuildRun(options, options.SampleDataFile is null ? MountPath : $"{MountPath}/model", []);

    internal static IReadOnlyList<string> BuildRunArgumentsForFile(StageRunOptions options) =>
        BuildRun(options, options.SampleDataFile is null ? FileMountPath : $"{MountPath}/model/input.play", FileInputArguments(options.SampleDataFile));

    internal static IReadOnlyList<string> BindStandalonePorts(IReadOnlyList<string> arguments, bool allowRemote, StageRuntimeOptions? runtime)
    {
        if (!allowRemote || runtime is not null) return arguments;
        var result = arguments.ToArray();
        for (var index = 1; index < result.Length; index++)
        {
            if (string.Equals(result[index - 1], "-p", StringComparison.Ordinal)) result[index] = $"0.0.0.0:{result[index]["127.0.0.1:".Length..]}";
        }
        return result;
    }

    static IReadOnlyList<string> BuildRun(StageRunOptions options, string modelMount, IReadOnlyList<string> input) =>
    [
        .. StageSettings.Override(
            [
                "run",
                .. DetachArguments(options.Detached),
                "--rm",
                "--name",
                options.Name,
                .. options.Runtime?.BuildNetworkArguments() ?? [],
                "-p",
                $"{PublishPrefix(options.Runtime)}{options.HostPort}:{ApiPort}",
                "-p",
                $"{PublishPrefix(options.Runtime)}{options.WorkbenchHostPort}:{WorkbenchPort}",
                "-v",
                $"{options.Path}:{modelMount}:ro",
                .. SampleDataArguments(options.SampleDataFile),
                .. options.Packages?.BuildVolumeArguments() ?? [],
                .. EngineArguments(options.Engine),
                .. options.Runtime?.BuildArguments() ?? [],
                .. options.ExtensionArguments ?? []
            ],
            options.StageSettings),
        $"{Image}:{options.Tag}",
        .. input
    ];

    static string[] DetachArguments(bool detached) => detached ? ["-d"] : [];

    static string PublishPrefix(StageRuntimeOptions? runtime) => runtime?.PublishPrefix ?? "127.0.0.1:";

    static string[] SampleDataArguments(string? sampleDataFile) => sampleDataFile is null ? [] : ["-v", $"{sampleDataFile}:{MountPath}/cratis-sample-data.play:ro"];

    static string[] FileInputArguments(string? sampleDataFile) => sampleDataFile is null ? [FileMountPath] : [];

    static string[] EngineArguments(string engine) => ["-e", $"Stage__Runtime__Engine={engine.ToLowerInvariant()}"];

    /// <summary>
    /// Reads the version of the Stage packages this CLI was built against.
    /// </summary>
    /// <returns>The tag to run by default.</returns>
    /// <remarks>
    /// The informational version carries build metadata after a <c language="csharp">+</c>, which is not part of the tag. A
    /// prerelease version has no published image, so it falls back rather than asking Docker for a tag that
    /// cannot exist - a locally built CLI should still be able to run a sandbox.
    /// </remarks>
    static string ResolveDefaultTag()
    {
        var informational = typeof(ArtifactRenderPlan).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(informational)) return FallbackTag;

        var version = informational.Split('+')[0];
        return version.Contains('-', StringComparison.Ordinal) || !System.Version.TryParse(version, out _)
            ? FallbackTag
            : version;
    }
}
