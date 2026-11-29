// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Build.for_BuildDocker;

public class when_handing_the_builder_credential_to_docker : Specification
{
    const string Image = "example/builder:1.2.3";
    const string ImageId = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    const string ContainerId = "23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef01";
    const string Manifest = "sha256:456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123";
    const string MediaType = "application/vnd.oci.image.manifest.v1+json";
    const string Sample = "fixture-æ-1234";
    static readonly StudioConfiguration _configuration = new() { Url = "https://studio.example", Organization = "acme", BuilderId = "builder1" };

    [Theory]
    [InlineData(0, "\n")]
    [InlineData(0, "stdin-v2\n")]
    [InlineData(0, "stdin-v1 \n")]
    [InlineData(0, "stdin-v1\r\n")]
    [InlineData(0, "\uFEFFstdin-v1\n")]
    [InlineData(1, "stdin-v1\n")]
    public async Task should_refuse_before_creating_a_container(int inspectExitCode, string labelOutput)
    {
        var docker = new FakeDocker { Inspection = new(inspectExitCode, $"{MediaType} {Manifest} {labelOutput}", Sample) };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => Run(docker, new(), new(Image, false), cancellationToken: TestContext.Current.CancellationToken));

        docker.Operations.ShouldContainOnly(["image", "image"]);
        docker.Inputs.ShouldBeEmpty();
        exception.Message.ShouldNotContain(Sample);
    }

    [Theory]
    [InlineData("application/vnd.oci.image.index.v1+json " + ImageId + " stdin-v1\n")]
    [InlineData("application/vnd.docker.distribution.manifest.list.v2+json " + ImageId + " stdin-v1\n")]
    [InlineData("stdin-v1\n")]
    [InlineData(MediaType + " unknown stdin-v1\n")]
    public async Task should_refuse_when_inspection_does_not_prove_a_single_platform_manifest(string imageInspection)
    {
        var docker = new FakeDocker { Inspection = new(0, imageInspection, string.Empty) };

        await Assert.ThrowsAsync<ArgumentException>(() => Run(docker, new(), new(Image, false), platform: "linux/amd64", cancellationToken: TestContext.Current.CancellationToken));

        docker.Operations.ShouldContainOnly(["image", "image"]);
        docker.Inputs.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, ImageId + "\n")]
    [InlineData(0, "\n")]
    [InlineData(1, Manifest + "\n")]
    public async Task should_remove_without_starting_a_container_whose_manifest_cannot_be_matched(int exitCode, string manifestOutput)
    {
        var docker = new FakeDocker { CreatedManifest = new(exitCode, manifestOutput, string.Empty) };

        await Assert.ThrowsAsync<ArgumentException>(() => Run(docker, new(), new(Image, false), platform: "linux/amd64", cancellationToken: TestContext.Current.CancellationToken));

        string.Join(',', docker.Operations).ShouldEqual("image,image,create,container,rm");
        docker.Inputs.ShouldBeEmpty();
        docker.Removed.ShouldContainOnly([ContainerId]);
    }

    [Theory]
    [InlineData(null, false, true, null, null, "image,image,create,container,start,rm")]
    [InlineData(null, false, true, null, "v8", "image,image,create,container,start,rm")]
    [InlineData(null, true, false, "linux/amd64", null, "pull,image,image,create,container,start,rm")]
    [InlineData(Image, false, true, "linux/amd64", null, "image,image,create,container,start,rm")]
    [InlineData(Image, false, false, null, null, "image,pull,image,image,create,container,start,rm")]
    public async Task should_only_give_the_checked_platform_the_credential_on_stdin(string? pinned, bool needsPull, bool local, string? platform, string? variant, string operations)
    {
        var docker = new FakeDocker { Local = local, Variant = variant };

        var exit = await Run(docker, new() { Image = pinned }, new(Image, needsPull), platform: platform, cancellationToken: TestContext.Current.CancellationToken);

        exit.ShouldEqual(3);
        string.Join(',', docker.Operations).ShouldEqual(operations);
        docker.Inputs.ShouldContainOnly([$"{Sample}\n"]);
        docker.ImageInspection!.ArgumentList[^1].ShouldEqual(ImageId);
        var selectedPlatform = platform ?? (variant is null ? "linux/arm64" : "linux/arm64/v8");
        Following(docker.ImageInspection, "--platform").ShouldEqual(selectedPlatform);
        Following(docker.Create!, "--platform").ShouldEqual(selectedPlatform);
        if (platform is not null && docker.Pull is not null) Following(docker.Pull, "--platform").ShouldEqual(platform);
        docker.Create!.ArgumentList.ShouldContain(ImageId);
        docker.Create.ArgumentList.ShouldContain("--pull=never");
        docker.Create.ArgumentList.ShouldContain("CRATIS_BUILDER_HANDOFF=stdin-v1");
        docker.Start!.ArgumentList[^1].ShouldEqual(ContainerId);
        foreach (var launch in new[] { docker.Create, docker.Start })
        {
            string.Join(' ', launch.ArgumentList).ShouldNotContain(Sample);
            launch.Environment.ContainsKey(StudioConnection.BuilderTokenVariable).ShouldBeFalse();
            launch.Environment.ContainsKey(BuildConnectSettings.McpSecretVariable).ShouldBeFalse();
            launch.Environment.Values.ShouldNotContain(Sample);
        }

        docker.Create.Environment[StudioConnection.BuilderIdVariable].ShouldEqual(_configuration.BuilderId);
        docker.Logs.Exists(line => line.Contains(Sample, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Fact]
    public async Task should_not_launch_docker_when_already_cancelled()
    {
        var docker = new FakeDocker();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(docker, new(), new(Image, false), cancellationToken: new CancellationToken(true)));

        docker.Operations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_remove_only_the_owned_container_when_handoff_is_cancelled_or_fails(bool cancelled)
    {
        using var cancellation = new CancellationTokenSource();
        var docker = new FakeDocker { RunContainer = FailHandoff };

        var failure = await Record.ExceptionAsync(() => Run(docker, new(), new(Image, false), cancellationToken: cancellation.Token));

        if (cancelled) Assert.IsType<OperationCanceledException>(failure, exactMatch: false);
        else Assert.IsType<ArgumentException>(failure);
        failure.Message.ShouldNotContain(Sample);
        docker.Removed.ShouldContainOnly([ContainerId]);
        docker.CleanupToken.IsCancellationRequested.ShouldBeFalse();
        docker.CleanupToken.CanBeCanceled.ShouldBeTrue();
        docker.CleanupToken.Equals(cancellation.Token).ShouldBeFalse();
        docker.Logs.Exists(line => line.Contains(Sample, StringComparison.Ordinal)).ShouldBeFalse();

        async Task<BuildProcessResult> FailHandoff(ProcessStartInfo start, string? input, Action<string>? onLine, CancellationToken token)
        {
            token.ShouldEqual(cancellation.Token);
            if (cancelled) await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            throw new IOException(Sample);
        }
    }

    [Theory]
    [InlineData("create", "image,image,create,rm")]
    [InlineData("container", "image,image,create,container,rm")]
    public async Task should_clean_up_if_cancellation_arrives_before_starting_the_container(string when, string operations)
    {
        using var cancellation = new CancellationTokenSource();
        var docker = new FakeDocker { OnCommand = CancelBeforeStart };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(docker, new(), new(Image, false), cancellationToken: cancellation.Token));

        string.Join(',', docker.Operations).ShouldEqual(operations);
        docker.Inputs.ShouldBeEmpty();
        docker.Removed.ShouldContainOnly([ContainerId]);
        docker.CleanupToken.IsCancellationRequested.ShouldBeFalse();

        Task CancelBeforeStart(string command) => command == when ? cancellation.CancelAsync() : Task.CompletedTask;
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    [InlineData(false, null)]
    public async Task should_require_ownership_to_clean_up_after_an_unconfirmed_create(bool owned, int? lookupsBeforeRegistration)
    {
        var docker = new FakeDocker { CreateExitCode = 1, RecoverOwner = owned, LookupsBeforeRegistration = lookupsBeforeRegistration };

        await Assert.ThrowsAsync<ArgumentException>(() => Run(docker, new(), new(Image, false), cancellationToken: TestContext.Current.CancellationToken));

        var name = Following(docker.Create!, "--name");
        docker.Inputs.ShouldBeEmpty();
        docker.OwnershipLookups.ShouldNotBeEmpty();
        docker.OwnershipLookups.TrueForAll(target => target == name).ShouldBeTrue();
        if (lookupsBeforeRegistration is { } missing) docker.OwnershipLookups.Count.ShouldEqual(missing + 1);
        else docker.RecoveryToken.IsCancellationRequested.ShouldBeTrue();

        if (owned)
        {
            docker.Removed.ShouldContainOnly([ContainerId]);
            docker.CleanupToken.ShouldEqual(docker.RecoveryToken);
        }
        else
        {
            docker.Removed.ShouldBeEmpty();
            docker.Logs.Exists(line => line.Contains(name, StringComparison.Ordinal)).ShouldBeTrue();
        }
    }

    [Cratis.Cli.for_DirectFileSecrets.given.unix_only.Fact]
    public async Task should_write_one_utf8_line_then_close_standard_input()
    {
        var docker = new FakeDocker { RunContainer = ReceiveInput };

        await Run(docker, new(), new(Image, false), cancellationToken: TestContext.Current.CancellationToken);

        static async Task<BuildProcessResult> ReceiveInput(ProcessStartInfo start, string? input, Action<string>? onLine, CancellationToken cancellationToken)
        {
            start.FileName = "/usr/bin/od";
            start.ArgumentList.Clear();
            foreach (var argument in new[] { "-An", "-v", "-tx1" }) start.ArgumentList.Add(argument);
            var result = await BuildProcess.Execute(start, input, null, cancellationToken);
            result.ExitCode.ShouldEqual(0);
            string.Concat(result.Output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ShouldEqual("666978747572652dc3a62d313233340a");
            return result;
        }
    }

    static string Following(ProcessStartInfo start, string flag) => start.ArgumentList[start.ArgumentList.IndexOf(flag) + 1];

    static Task<int> Run(FakeDocker docker, BuildRunSettings settings, BuilderImageChoice choice, string? platform = null, CancellationToken cancellationToken = default) =>
        BuildDocker.Run(settings, choice, _configuration, Sample, docker.Logs.Add, cancellationToken, docker.Execute, platform);

    sealed class FakeDocker
    {
        public bool Local { get; set; } = true;
        public List<string> Operations { get; } = [];
        public List<string> Inputs { get; } = [];
        public List<string> Logs { get; } = [];
        public List<string> Removed { get; } = [];
        public List<string> OwnershipLookups { get; } = [];
        public string? Variant { get; init; }
        public BuildProcessResult Inspection { get; init; } = new(0, $"{MediaType} {Manifest} stdin-v1\n", string.Empty);
        public BuildProcessResult CreatedManifest { get; init; } = new(0, $"{Manifest}\n", string.Empty);
        public int CreateExitCode { get; init; }
        public bool RecoverOwner { get; init; }
        public int? LookupsBeforeRegistration { get; init; } = 0;
        public ProcessStartInfo? ImageInspection { get; set; }
        public ProcessStartInfo? Pull { get; set; }
        public ProcessStartInfo? Create { get; set; }
        public ProcessStartInfo? Start { get; set; }
        public CancellationToken CleanupToken { get; set; }
        public CancellationToken RecoveryToken { get; set; }
        public Func<string, Task>? OnCommand { get; init; }
        public BuildDocker.DockerProcess? RunContainer { get; init; }

        public async Task<BuildProcessResult> Execute(ProcessStartInfo start, string? input, Action<string>? onLine, CancellationToken cancellationToken)
        {
            var operation = start.ArgumentList[0];
            Operations.Add(operation);
            if (OnCommand is not null) await OnCommand(operation);
            if (input is not null) Inputs.Add(input);
            if (operation == "start")
            {
                Start = start;
                onLine?.Invoke(Sample);
                return RunContainer is null ? Result(3) : await RunContainer(start, input, onLine, cancellationToken);
            }

            return ExecuteWithoutInput(start, operation, cancellationToken);
        }

        BuildProcessResult ExecuteWithoutInput(ProcessStartInfo start, string operation, CancellationToken cancellationToken)
        {
            switch (operation)
            {
                case "pull":
                    Pull = start;
                    Local = true;
                    return Result(0);
                case "create":
                    Create = start;
                    return Result(CreateExitCode, CreateExitCode == 0 ? ContainerId : string.Empty);
                case "container" when start.ArgumentList[^1] == ContainerId:
                    return CreatedManifest;
                case "container":
                    return InspectOwnership(start.ArgumentList[^1], cancellationToken);
                case "rm":
                    Removed.Add(start.ArgumentList[^1]);
                    CleanupToken = cancellationToken;
                    return Result(0);
                case "image" when start.ArgumentList.Contains("--platform"):
                    ImageInspection = start;
                    return Inspection;
                default:
                    return Local
                        ? Result(0, ImageIdentity())
                        : new(1, string.Empty, $"Error response from daemon: No such image: {Image}");
            }
        }

        BuildProcessResult InspectOwnership(string name, CancellationToken cancellationToken)
        {
            RecoveryToken = cancellationToken;
            OwnershipLookups.Add(name);
            if (LookupsBeforeRegistration is not { } missing || OwnershipLookups.Count <= missing)
            {
                return new(1, string.Empty, $"Error response from daemon: No such container: {name}");
            }

            var ownerLabel = Following(Create!, "--label");
            var owner = RecoverOwner ? ownerLabel[(ownerLabel.IndexOf('=') + 1)..] : "someone-else";
            return Result(0, $"{ContainerId} {owner}");
        }

        string ImageIdentity()
        {
            var variant = Variant is null ? string.Empty : $", \"Variant\": \"{Variant}\"";
            return $"{{\"Id\":\"{ImageId}\", \"Os\":\"linux\", \"Architecture\":\"arm64\"{variant}}}";
        }

        static BuildProcessResult Result(int code, string output = "") => new(code, $"{output}\n", string.Empty);
    }
}
