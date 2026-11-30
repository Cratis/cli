// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments;
using Cratis.Environments.Secrets;

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_the_environment_names_an_unsupported_mail_setting : given.an_onboarding_model
{
    [Theory]
    [InlineData("onboarding.email.server/extra")]
    [InlineData("onboarding.email.server.Host")]
    async Task should_refuse_to_start(string key)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await UseLegalDocument("terms.md", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_folder, "terms.md"), Terms, cancellationToken);
        var environment = ProjectEnvironment.Open(_project, "development", PassphraseSources.Fixed("spec passphrase"));
        await environment.SetAsync(key, "example-value", secret: true, cancellationToken);

        (await Run(_folder).WaitAsync(TimeSpan.FromSeconds(20), cancellationToken)).ShouldEqual(ExitCodes.ValidationError);
        DockerArguments.ShouldBeEmpty();
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
        Directory.Exists(Path.Combine(_project.ProjectRoot, ".cratis", "local", "mail")).ShouldBeFalse();
    }
}
