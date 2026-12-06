// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_a_legal_document_is_outside_the_model : given.an_onboarding_model
{
    [Theory]
    [InlineData("sibling")]
    [InlineData("directory link")]
    [InlineData("hard link")]
    async Task should_refuse_to_start(string location)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var document = $"../{Path.GetFileName(_outside)}/terms.md";
        if (location == "directory link")
        {
            await CreateLink(Path.Combine(_folder, "legal"), _outside, directory: true, cancellationToken);
            document = "legal/terms.md";
        }
        else if (location == "hard link")
        {
            document = "linked-terms.md";
            await CreateLink(Path.Combine(_folder, document), _sentinel, directory: false, cancellationToken);
        }

        await UseLegalDocument(document, cancellationToken);
        (await Run(_folder).WaitAsync(TimeSpan.FromSeconds(20), cancellationToken)).ShouldEqual(ExitCodes.ValidationError);
        DockerArguments.ShouldBeEmpty();
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
        Directory.Exists(Path.Combine(_project.ProjectRoot, ".cratis", "local", "mail")).ShouldBeFalse();
    }
}
