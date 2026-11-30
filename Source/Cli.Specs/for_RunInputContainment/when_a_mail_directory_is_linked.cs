// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_a_mail_directory_is_linked : given.an_onboarding_model
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_refuse_to_start(bool linkedParent)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await UseLegalDocument("terms.md", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_folder, "terms.md"), Terms, cancellationToken);
        var local = Path.Combine(_project.ProjectRoot, ".cratis", "local");
        var link = linkedParent ? local : Path.Combine(Directory.CreateDirectory(local).FullName, "mail");
        await CreateLink(link, _outside, directory: true, cancellationToken);

        (await Run(_folder).WaitAsync(TimeSpan.FromSeconds(20), cancellationToken)).ShouldEqual(ExitCodes.ValidationError);
        DockerArguments.ShouldBeEmpty();
        Directory.GetFileSystemEntries(_outside).ShouldContainOnly(_sentinel);
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
    }
}
