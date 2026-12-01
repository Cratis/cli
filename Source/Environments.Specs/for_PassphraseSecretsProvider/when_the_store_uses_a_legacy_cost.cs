// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_PassphraseSecretsProvider;

public class when_the_store_uses_a_legacy_cost : a_store_with_chosen_parameters
{
    string _resolved;
    Exception _write;
    string _before;
    string _afterWrite;
    string _saltBefore;
    int _iterationsAfterRotation;
    string _saltAfterRotation;
    string _resolvedAfterRotation;

    async Task Because()
    {
        WriteStore("production", "pass", KdfParameters.LegacyMinimumIterations);
        AddSecret("production", "pass", "smtp:password", "the value");
        _before = FileText("production");
        _saltBefore = _environments.Load("production").EncryptionSalt;

        _resolved = await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("pass")).GetValueAsync("smtp:password");
        _write = await Catch.Exception(() => ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("pass")).SetAsync("other", "x", secret: true));
        _afterWrite = FileText("production");

        await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("pass", "new")).ChangePassphraseAsync();
        var rotated = _environments.Load("production");
        _iterationsAfterRotation = rotated.Kdf.Iterations;
        _saltAfterRotation = rotated.EncryptionSalt;
        _resolvedAfterRotation = await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("new")).GetValueAsync("smtp:password");
    }

    [Fact] void should_still_read_the_secret() => _resolved.ShouldEqual("the value");
    [Fact] void should_refuse_writing_secrets() => _write.ShouldBeOfExactType<EnvironmentException>();
    [Fact] void should_point_at_the_rotation_command() => _write.Message.ShouldContain("cratis env change-passphrase");
    [Fact] void should_leave_the_file_unchanged_by_the_refused_write() => _afterWrite.ShouldEqual(_before);
    [Fact] void should_write_the_default_cost_when_rotating() => _iterationsAfterRotation.ShouldEqual(KdfParameters.Default.Iterations);
    [Fact] void should_write_a_new_salt_when_rotating() => _saltAfterRotation.ShouldNotEqual(_saltBefore);
    [Fact] void should_keep_the_secret_after_rotating() => _resolvedAfterRotation.ShouldEqual("the value");
}
