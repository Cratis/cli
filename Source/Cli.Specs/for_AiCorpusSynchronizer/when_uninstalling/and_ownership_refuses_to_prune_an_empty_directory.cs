// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_uninstalling;

public class and_ownership_refuses_to_prune_an_empty_directory : given.an_ownership_plan
{
    string _directory = null!;

    void Establish() => _directory = Path.Combine(AiProjectPaths.PhysicalRoot(_project), AiCorpusSynchronizer.ManagedRoot, "rules");

    void Because()
    {
        var operations = new AiFileOperations(false)
        {
            ObserveDestination = (kind, path) =>
            {
                if (kind == "delete" && path == _directory) throw new AiMcpConfigurationInvalid("Ownership refused the deletion.");
            }
        };
        _result = AiCorpusSynchronizer.Uninstall(_project, false, false, operations);
    }

    [Fact] void should_finish_the_uninstall() => File.Exists(ManifestPath).ShouldBeFalse();
    [Fact] void should_keep_the_directory_empty() => Directory.EnumerateFileSystemEntries(_directory).ShouldBeEmpty();
    [Fact] void should_warn_about_the_skipped_directory() => _result.Warnings!.Any(warning => warning.Contains(".cratis/ai/rules", StringComparison.Ordinal)).ShouldBeTrue();
}
