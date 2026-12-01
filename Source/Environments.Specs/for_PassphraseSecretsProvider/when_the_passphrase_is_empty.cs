// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_PassphraseSecretsProvider;

public class when_the_passphrase_is_empty : a_store_with_chosen_parameters
{
    Exception _create;
    bool _created;
    Exception _rotateToEmpty;
    string _before;
    string _resolved;
    Exception _write;
    string _resolvedAfterRotation;

    async Task Because()
    {
        _create = await Catch.Exception(() => Task.FromResult(ProjectEnvironment.Create(_environments, "new-one", null, PassphraseSources.Fixed(string.Empty))));
        _created = _environments.Exists("new-one");

        WriteStore("production", string.Empty, KdfParameters.Default.Iterations);
        AddSecret("production", string.Empty, "key", "the value");
        _before = FileText("production");

        _rotateToEmpty = await Catch.Exception(() => ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed(string.Empty, string.Empty)).ChangePassphraseAsync());
        _resolved = await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed(string.Empty)).GetValueAsync("key");
        _write = await Catch.Exception(() => ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed(string.Empty)).SetAsync("other", "x", secret: true));

        await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed(string.Empty, "non-empty")).ChangePassphraseAsync();
        _resolvedAfterRotation = await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("non-empty")).GetValueAsync("key");
    }

    [Fact] void should_refuse_creating_with_it() => _create.ShouldBeOfExactType<EnvironmentException>();
    [Fact] void should_not_create_the_file() => _created.ShouldBeFalse();
    [Fact] void should_refuse_rotating_to_it() => _rotateToEmpty.ShouldBeOfExactType<EnvironmentException>();
    [Fact] void should_still_read_an_existing_store() => _resolved.ShouldEqual("the value");
    [Fact] void should_refuse_writing_to_an_existing_store() => _write.ShouldBeOfExactType<EnvironmentException>();
    [Fact] void should_recover_by_rotating_to_a_non_empty_passphrase() => _resolvedAfterRotation.ShouldEqual("the value");
}
