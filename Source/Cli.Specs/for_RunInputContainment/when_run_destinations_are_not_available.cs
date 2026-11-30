// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_run_destinations_are_not_available : given.an_onboarding_model
{
    [Theory]
    [InlineData("file", "../../models-other/terms.md")]
    [InlineData("directory", "../../models-other")]
    [InlineData("linked directory", "nested/terms.md")]
    [InlineData("existing file", "terms.md")]
    [InlineData("duplicate", "new/first")]
    async Task should_refuse_before_writing_or_starting(string condition, string destination)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        if (condition == "linked directory" && OperatingSystem.IsWindows()) Assert.Skip("Requires a symbolic link.");
        var root = Directory.CreateDirectory(Path.Combine(_folder, "private-run")).FullName;
        var existing = Path.Combine(root, "terms.md");
        if (condition == "existing file") await File.WriteAllTextAsync(existing, "existing contents", cancellationToken);
        if (condition == "linked directory") Directory.CreateSymbolicLink(Path.Combine(root, "nested"), _outside);
        var directories = condition == "directory" ? new[] { destination } : [];
        List<PlannedFile> files = [new("new/first", "first")];
        if (condition != "directory") files.Add(new(destination, "second"));
        var plan = new RunStackPlan("network", new("network", "stage", "127.0.0.1", [], []), directories, files, [], [], "http://localhost:8080", null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunStackHost.Prepare(plan, root, cancellationToken));
        DockerArguments.ShouldBeEmpty();
        Directory.Exists(Path.Combine(root, "new")).ShouldBeFalse();
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
        if (condition == "existing file") (await File.ReadAllTextAsync(existing, cancellationToken)).ShouldEqual("existing contents");
    }
}
