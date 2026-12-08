// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_configuration_folder_is_a_link : given.a_repository_with_an_ai_install
{
    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    string _elsewhere = null!;
    string _outside = null!;

    void Establish()
    {
        if (!SupportsSymbolicLinks) return;
        _elsewhere = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cratis-specs-aiupdate-link", Guid.NewGuid().ToString("N"))).FullName;
        _outside = Path.Combine(_elsewhere, "ai.json");
        File.Copy(_rendered, _outside);
        Directory.Delete(Path.Combine(_app, ".cratis"), recursive: true);
        Directory.CreateSymbolicLink(Path.Combine(_app, ".cratis"), _elsewhere);
    }

    void Because()
    {
        if (SupportsSymbolicLinks) CreatedProjectAiUpdate.Run(_app, new HashSet<string> { _rendered }, []);
    }

    [Fact]
    void should_not_delete_anything_through_the_link()
    {
        if (SupportsSymbolicLinks) File.Exists(_outside).ShouldBeTrue();
    }
}
