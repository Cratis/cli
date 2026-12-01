// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_EnvironmentPassphraseSource;

public class when_the_passphrase_file_is_configured : a_store_with_chosen_parameters
{
    string? _previousFile;
    string? _previousDirect;
    string _file;

    void Establish()
    {
        _previousFile = Environment.GetEnvironmentVariable(PassphraseSources.PassphraseFileVariable);
        _previousDirect = Environment.GetEnvironmentVariable(PassphraseSources.PassphraseVariable);
        _file = Path.Combine(_root, "passphrase");
        Environment.SetEnvironmentVariable(PassphraseSources.PassphraseFileVariable, _file);
        Environment.SetEnvironmentVariable(PassphraseSources.PassphraseVariable, null);
    }

    void Destroy()
    {
        Environment.SetEnvironmentVariable(PassphraseSources.PassphraseFileVariable, _previousFile);
        Environment.SetEnvironmentVariable(PassphraseSources.PassphraseVariable, _previousDirect);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("\r\n\r\n")]
    async Task should_refuse_init_and_rotation_without_changing_the_old_document(string content)
    {
        await File.WriteAllTextAsync(_file, "old", TestContext.Current.CancellationToken);
        ProjectEnvironment.Create(_environments, "production", null, PassphraseSources.FromEnvironment());
        var before = FileText("production");

        await File.WriteAllTextAsync(_file, content, TestContext.Current.CancellationToken);
        var init = await Catch.Exception(() => Task.FromResult(ProjectEnvironment.Create(_environments, "other", null, PassphraseSources.FromEnvironment(PassphraseSources.Fixed("fallback")))));

        await File.WriteAllTextAsync(_file, "old", TestContext.Current.CancellationToken);
        var newFile = _file + ".new";
        await File.WriteAllTextAsync(newFile, content, TestContext.Current.CancellationToken);
        Environment.SetEnvironmentVariable(PassphraseSources.NewPassphraseFileVariable, newFile);
        var source = PassphraseSources.FromEnvironment(PassphraseSources.Fixed("fallback"), newFallsBackToCurrent: false);
        var rotate = await Catch.Exception(() => ProjectEnvironment.Open(_environments, "production", source).ChangePassphraseAsync());
        Environment.SetEnvironmentVariable(PassphraseSources.NewPassphraseFileVariable, null);

        init.ShouldBeOfExactType<EnvironmentException>();
        _environments.Exists("other").ShouldBeFalse();
        rotate.ShouldBeOfExactType<EnvironmentException>();
        FileText("production").ShouldEqual(before);
    }

    [Fact]
    async Task should_use_a_non_empty_file_without_the_line_ending()
    {
        await File.WriteAllTextAsync(_file, "correct horse\n", TestContext.Current.CancellationToken);
        var environment = ProjectEnvironment.Create(_environments, "production", null, PassphraseSources.FromEnvironment());
        await environment.SetAsync("key", "value", secret: true, TestContext.Current.CancellationToken);

        var resolved = await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("correct horse")).GetValueAsync("key", TestContext.Current.CancellationToken);

        resolved.ShouldEqual("value");
    }
}
