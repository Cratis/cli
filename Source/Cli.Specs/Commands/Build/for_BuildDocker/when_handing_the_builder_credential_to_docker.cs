// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Build.for_BuildDocker;

public class when_handing_the_builder_credential_to_docker : Specification
{
    const string Image = "example/builder:1.2.3";
    const string ImageId = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    const string Sample = "fixture-æ-1234";
    const string LabelFormat = "{{ index .Config.Labels \"io.cratis.builder.handoff\" }}";
    static readonly StudioConfiguration _configuration = new() { Url = "https://studio.example", Organization = "acme", BuilderId = "builder1" };

    [Theory]
    [InlineData(0, "\n")]
    [InlineData(0, "stdin-v2\n")]
    [InlineData(0, "stdin-v1 \n")]
    [InlineData(0, "stdin-v1\r\n")]
    [InlineData(0, "\uFEFFstdin-v1\n")]
    [InlineData(1, "stdin-v1\n")]
    public async Task should_refuse_before_launching_a_container(int inspectExitCode, string labelOutput)
    {
        var docker = new FakeDocker(new(inspectExitCode, labelOutput, Sample));

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => Run(docker, new(), new(Image, false)));

        docker.Operations.ShouldContainOnly(["image", "image"]);
        docker.Inputs.ShouldBeEmpty();
        exception.Message.ShouldNotContain(Sample);
    }

    [Theory]
    [InlineData(null, false, true, "image,image,run")]
    [InlineData(null, true, false, "pull,image,image,run")]
    [InlineData(Image, false, true, "image,image,run")]
    [InlineData(Image, false, false, "image,pull,image,image,run")]
    public async Task should_only_give_the_checked_image_the_credential_on_stdin(string? pinned, bool needsPull, bool local, string operations)
    {
        var docker = new FakeDocker(new(0, "stdin-v1\n", string.Empty)) { Local = local };

        var exit = await Run(docker, new() { Image = pinned }, new(Image, needsPull));

        exit.ShouldEqual(3);
        string.Join(',', docker.Operations).ShouldEqual(operations);
        docker.Inputs.ShouldContainOnly([$"{Sample}\n"]);
        docker.InspectedImage.ShouldEqual(ImageId);
        docker.Container!.ArgumentList.ShouldContain(ImageId);
        docker.Container.ArgumentList.ShouldContain("--pull=never");
        docker.Container.ArgumentList.ShouldContain("CRATIS_BUILDER_HANDOFF=stdin-v1");
        string.Join(' ', docker.Container.ArgumentList).ShouldNotContain(Sample);
        docker.Container.Environment.ContainsKey(StudioConnection.BuilderTokenVariable).ShouldBeFalse();
        docker.Container.Environment.ContainsKey(BuildConnectSettings.McpSecretVariable).ShouldBeFalse();
        docker.Container.Environment.Values.ShouldNotContain(Sample);
        docker.Container.Environment[StudioConnection.BuilderIdVariable].ShouldEqual(_configuration.BuilderId);
        docker.Logs.Exists(line => line.Contains(Sample, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Cratis.Cli.for_DirectFileSecrets.given.unix_only.Fact]
    public async Task should_write_one_utf8_line_then_close_standard_input()
    {
        var docker = new FakeDocker(new(0, "stdin-v1\n", string.Empty)) { RunContainer = ReceiveInput };

        await Run(docker, new(), new(Image, false));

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

    static Task<int> Run(FakeDocker docker, BuildRunSettings settings, BuilderImageChoice choice) =>
        BuildDocker.Run(settings, choice, _configuration, Sample, docker.Logs.Add, CancellationToken.None, docker.Execute);

    sealed class FakeDocker(BuildProcessResult inspect)
    {
        public bool Local { get; set; } = true;
        public List<string> Operations { get; } = [];
        public List<string> Inputs { get; } = [];
        public List<string> Logs { get; } = [];
        public string? InspectedImage { get; set; }
        public ProcessStartInfo? Container { get; set; }
        public BuildDocker.DockerProcess? RunContainer { get; init; }

        public Task<BuildProcessResult> Execute(ProcessStartInfo start, string? input, Action<string>? onLine, CancellationToken cancellationToken)
        {
            var operation = start.ArgumentList[0];
            Operations.Add(operation);
            if (input is not null) Inputs.Add(input);
            if (operation == "run")
            {
                Container = start;
                onLine?.Invoke(Sample);
                return RunContainer?.Invoke(start, input, onLine, cancellationToken) ?? Task.FromResult(new BuildProcessResult(3, string.Empty, string.Empty));
            }

            if (operation == "pull")
            {
                Local = true;
                return Task.FromResult(new BuildProcessResult(0, string.Empty, string.Empty));
            }

            if (start.ArgumentList.Contains(LabelFormat))
            {
                InspectedImage = start.ArgumentList[^1];
                return Task.FromResult(inspect);
            }

            return Task.FromResult(Local
                ? new BuildProcessResult(0, $"{ImageId}\n", string.Empty)
                : new BuildProcessResult(1, string.Empty, $"Error response from daemon: No such image: {Image}"));
        }
    }
}
