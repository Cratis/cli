// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment.on_windows;

[Collection(CliSpecsCollection.Name)]
public class when_a_run_destination_ends_with_a_dot_or_space : given.an_onboarding_model
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    [Theory(Skip = "Requires Windows filename normalization.", SkipUnless = nameof(IsWindows))]
    [InlineData("terms.md.")]
    [InlineData("terms.md ")]
    async Task should_refuse_before_writing_or_starting(string destination)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = Directory.CreateDirectory(Path.Combine(_folder, "private-run")).FullName;
        var plan = new RunStackPlan("network", new("network", "stage", "127.0.0.1", [], []), [], [new("first", "first"), new(destination, "second")], [], [], "http://localhost:8080", null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunStackHost.Prepare(plan, root, cancellationToken));
        DockerArguments.ShouldBeEmpty();
        Directory.GetFileSystemEntries(root).ShouldBeEmpty();
        (await File.ReadAllTextAsync(_sentinel, cancellationToken)).ShouldEqual("outside contents");
    }
}
