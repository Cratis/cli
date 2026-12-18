// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSource.when_disposing;

public class and_a_checkout_contains_a_directory_link : given.a_temporary_root
{
    string _checkout;
    string _sentinel;
    bool _linkCreated;
    FileAttributes _attributes;

    void Establish()
    {
        _checkout = Directory.CreateDirectory(Path.Combine(_root, "checkout")).FullName;
        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        _sentinel = Path.Combine(outside, "sentinel.txt");
        File.WriteAllText(_sentinel, "outside checkout");
        File.SetAttributes(_sentinel, FileAttributes.ReadOnly);
        _attributes = File.GetAttributes(_sentinel);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_checkout, "outside"), outside);
            _linkCreated = true;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            // Link creation is not permitted on every host.
        }
    }

    void Because() => AiCorpus.DeleteFolder(_checkout);

    [Fact]
    void should_delete_only_the_checkout()
    {
        Assert.SkipUnless(_linkCreated, "The host does not permit directory symbolic links.");
        Directory.Exists(_checkout).ShouldBeFalse();
        File.Exists(_sentinel).ShouldBeTrue();
        File.GetAttributes(_sentinel).ShouldEqual(_attributes);
    }

    void Destroy()
    {
        if (File.Exists(_sentinel)) File.SetAttributes(_sentinel, FileAttributes.Normal);
    }
}
