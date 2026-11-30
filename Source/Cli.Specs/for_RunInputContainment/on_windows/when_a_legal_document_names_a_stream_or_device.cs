// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment.on_windows;

[Collection(CliSpecsCollection.Name)]
public class when_a_legal_document_names_a_stream_or_device : given.an_onboarding_model
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    [Theory(Skip = "Requires Windows path handling.", SkipUnless = nameof(IsWindows))]
    [InlineData("terms.md:extra", true)]
    [InlineData("NUL.md", false)]
    async Task should_refuse_to_start(string name, bool stream)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Combine(_folder, "terms.md"), Terms, cancellationToken);
        var path = Path.Combine(_folder, name);
        if (stream) await File.WriteAllTextAsync(path, "other contents", cancellationToken);
        await UseLegalDocument(name, cancellationToken);

        (await Run(_folder).WaitAsync(TimeSpan.FromSeconds(20), cancellationToken)).ShouldEqual(ExitCodes.ValidationError);
        DockerArguments.ShouldBeEmpty();
        if (stream) (await File.ReadAllTextAsync(path, cancellationToken)).ShouldEqual("other contents");
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
    }
}
