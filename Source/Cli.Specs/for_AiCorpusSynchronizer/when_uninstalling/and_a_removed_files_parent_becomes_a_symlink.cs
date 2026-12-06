// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_uninstalling;

public class and_a_removed_files_parent_becomes_a_symlink : given.an_ownership_plan
{
    string _parent = null!;
    string _target = null!;

    void Establish()
    {
        _parent = Path.Combine(AiProjectPaths.PhysicalRoot(_project), AiCorpusSynchronizer.ManagedRoot, "rules");
        _target = Directory.CreateDirectory(Path.Combine(_corpus, "local-rules")).FullName;
    }

    void Because()
    {
        var operations = new AiFileOperations(false)
        {
            ObserveDestination = (kind, path) =>
            {
                if (kind != "delete" || path != _parent) return;
                Directory.Delete(_parent);
                Directory.CreateSymbolicLink(_parent, _target);
            }
        };
        _result = AiCorpusSynchronizer.Uninstall(_project, false, false, operations);
    }

    [Fact] void should_finish_the_uninstall() => File.Exists(ManifestPath).ShouldBeFalse();
    [Fact] void should_keep_the_link() => new DirectoryInfo(_parent).LinkTarget.ShouldEqual(_target);
    [Fact] void should_keep_the_target() => Directory.Exists(_target).ShouldBeTrue();
}
