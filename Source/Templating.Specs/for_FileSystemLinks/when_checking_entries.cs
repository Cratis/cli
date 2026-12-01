// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.Specs.for_FileSystemLinks;

public class when_checking_entries : Specification, IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    readonly string _file;
    readonly string _directory;
    readonly bool _linksSupported = true;

    public when_checking_entries()
    {
        Directory.CreateDirectory(_root);
        _file = Path.Combine(_root, "file.txt");
        _directory = Path.Combine(_root, "directory");
        File.WriteAllText(_file, "content");
        Directory.CreateDirectory(_directory);

        try
        {
            File.CreateSymbolicLink(Path.Combine(_root, "file-link"), _file);
            Directory.CreateSymbolicLink(Path.Combine(_root, "directory-link"), _directory);
            File.CreateSymbolicLink(Path.Combine(_root, "dangling-link"), Path.Combine(_root, "missing"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            _linksSupported = false;
        }
    }

    [Fact] void should_not_treat_a_regular_file_as_a_link() => FileSystemLinks.IsLink(_file).ShouldBeFalse();
    [Fact] void should_not_treat_a_regular_directory_as_a_link() => FileSystemLinks.IsLink(_directory).ShouldBeFalse();
    [Fact] void should_not_treat_a_missing_path_as_a_link() => FileSystemLinks.IsLink(Path.Combine(_root, "missing")).ShouldBeFalse();
    [Fact] void should_treat_a_file_symlink_as_a_link() => (!_linksSupported || FileSystemLinks.IsLink(Path.Combine(_root, "file-link"))).ShouldBeTrue();
    [Fact] void should_treat_a_directory_symlink_as_a_link() => (!_linksSupported || FileSystemLinks.IsLink(new DirectoryInfo(Path.Combine(_root, "directory-link")))).ShouldBeTrue();
    [Fact] void should_treat_a_dangling_symlink_as_a_link() => (!_linksSupported || FileSystemLinks.IsLink(Path.Combine(_root, "dangling-link"))).ShouldBeTrue();

    public void Dispose()
    {
        Directory.Delete(_root, true);
        GC.SuppressFinalize(this);
    }
}
