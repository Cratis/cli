// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_replacing_a_file_with_a_restricted_mode : given.a_pi_corpus
{
    const string UpdatedRule = "# Updated shared rule";
    const UnixFileMode Restricted = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    void Establish()
    {
        AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
        File.WriteAllText(Path.Combine(_corpus, AiCorpusSynchronizer.ManagedRoot, "rules", "general.md"), UpdatedRule);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Installed("general.md"), Restricted);
    }

    [Fact]
    void should_keep_the_existing_permissions()
    {
        if (OperatingSystem.IsWindows()) return;

        AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);

        File.ReadAllText(Installed("general.md")).ShouldContain(UpdatedRule);
        File.GetUnixFileMode(Installed("general.md")).ShouldEqual(Restricted);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    void should_update_and_warn_if_the_mode_cannot_be_copied(Type errorType)
    {
        if (OperatingSystem.IsWindows()) return;

        var operations = new AiFileOperations(false)
        {
            SetReplacementUnixFileMode = (_, _) => throw (Exception)Activator.CreateInstance(errorType)!
        };

        var result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, operations));

        result.Conflicts.ShouldBeEmpty();
        File.ReadAllText(Installed("general.md")).ShouldContain(UpdatedRule);
        result.Warnings!.Any(warning => warning.Contains("general.md", StringComparison.Ordinal)).ShouldBeTrue();
    }
}
