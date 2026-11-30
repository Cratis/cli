// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments;
using Cratis.Environments.Secrets;

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_the_environment_names_an_unsupported_mail_setting : given.an_extension_capable_model
{
    [Theory]
    [InlineData("onboarding.email.server/extra", false)]
    [InlineData("onboarding.email.server.Host", false)]
    [InlineData("onboarding.email.server/extra", true)]
    async Task should_refuse_to_start_without_requesting_a_passphrase(string key, bool extensions)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigureRun(extensions, cancellationToken);
        var environment = ProjectEnvironment.Open(_project, "development", PassphraseSources.Fixed("spec passphrase"));
        await environment.SetAsync(key, "example-value", secret: true, cancellationToken);

        var passphrase = new RecordingPassphrase();
        var command = new RunCommand(passphrase, (plan, path, token) => plan.Write(path, token));
        (await command.ExecuteAsync(null!, new() { Path = _folder, Output = OutputFormats.JsonCompact }, cancellationToken)).ShouldEqual(ExitCodes.ValidationError);
        passphrase.Lookups.ShouldEqual(0);
        DockerArguments.ShouldBeEmpty();
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
        Directory.Exists(Path.Combine(_project.ProjectRoot, ".cratis", "local", "mail")).ShouldBeFalse();
    }

    sealed class RecordingPassphrase : IPassphraseSource
    {
        public int Lookups { get; private set; }

        public string GetPassphrase()
        {
            Lookups++;
            return "spec passphrase";
        }

        public string GetNewPassphrase() => GetPassphrase();
    }
}
