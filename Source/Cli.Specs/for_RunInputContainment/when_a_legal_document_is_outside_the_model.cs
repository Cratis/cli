// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_a_legal_document_is_outside_the_model : given.an_onboarding_model
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_refuse_to_start(bool linked)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        if (linked && OperatingSystem.IsWindows()) Assert.Skip("Requires a symbolic link.");
        var document = $"../{Path.GetFileName(_outside)}/terms.md";
        if (linked)
        {
            Directory.CreateSymbolicLink(Path.Combine(_folder, "legal"), _outside);
            document = "legal/terms.md";
        }

        await UseLegalDocument(document, cancellationToken);
        (await Run(_folder).WaitAsync(TimeSpan.FromSeconds(20), cancellationToken)).ShouldEqual(ExitCodes.ValidationError);
        DockerArguments.ShouldBeEmpty();
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
        Directory.Exists(Path.Combine(_project.ProjectRoot, ".cratis", "local", "mail")).ShouldBeFalse();
    }
}
