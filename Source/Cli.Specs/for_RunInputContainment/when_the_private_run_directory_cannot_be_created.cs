// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Environments.Secrets;

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_the_private_run_directory_cannot_be_created : given.an_onboarding_model
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_a_validation_error_without_starting(bool denied)
    {
        Exception failure = denied ? new UnauthorizedAccessException() : new IOException();
        var command = new RunCommand(
            PassphraseSources.Fixed("spec passphrase"),
            (plan, path, token) => plan.Write(path, token),
            () => throw failure);

        var result = await command.ExecuteAsync(null!, new() { Path = _folder, Output = OutputFormats.JsonCompact }, TestContext.Current.CancellationToken);

        result.ShouldEqual(ExitCodes.ValidationError);
        JsonElement.Parse(_error.ToString()).GetProperty("error").GetString().ShouldEqual(ExitCodes.ValidationErrorCode);
        DockerArguments.ShouldBeEmpty();
    }
}
