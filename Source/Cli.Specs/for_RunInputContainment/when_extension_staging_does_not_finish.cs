// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments.Secrets;

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_extension_staging_does_not_finish : given.an_extension_capable_model
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_remove_the_staged_files_without_starting_docker(bool cancel)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var cancellationToken = cancellation.Token;
        await ConfigureRun(extensions: true, cancellationToken);
        string? runDirectory = null;
        var command = new RunCommand(PassphraseSources.Fixed("spec passphrase"), async (_, directory, token) =>
        {
            runDirectory = directory;
            var secrets = Path.Combine(directory, "authproxy", "secrets");
            File.Exists(Path.Combine(secrets, "authentication.providers.GitHub.clientSecret")).ShouldBeTrue();
            File.Exists(Path.Combine(secrets, "onboarding.attestation.privateKeyPem")).ShouldBeTrue();
            var destination = Path.Combine(directory, "stage-extension-secrets.env");
            if (cancel) await cancellation.CancelAsync();
            else Directory.CreateDirectory(destination);
            await File.WriteAllTextAsync(destination, "example-value", token);
            throw new InvalidOperationException("The staging operation was expected to fail.");
        });

        var failure = await Record.ExceptionAsync(() => command.ExecuteAsync(null!, new() { Path = _folder, Output = OutputFormats.JsonCompact }, cancellationToken));
        if (cancel) Assert.IsType<OperationCanceledException>(failure, exactMatch: false);
        else Assert.True(failure is IOException or UnauthorizedAccessException, failure?.ToString());
        runDirectory.ShouldNotBeNull();
        Directory.Exists(runDirectory).ShouldBeFalse();
        DockerArguments.ShouldBeEmpty();
    }
}
