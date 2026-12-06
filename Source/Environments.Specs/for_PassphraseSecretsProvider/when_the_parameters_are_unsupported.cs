// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_PassphraseSecretsProvider;

public class when_the_parameters_are_unsupported : a_store_with_chosen_parameters
{
    [Theory]
    [InlineData("pbkdf2-sha1", 600_000, null)]
    [InlineData(KdfParameters.Pbkdf2Sha256, 99_999, null)]
    [InlineData(KdfParameters.Pbkdf2Sha256, 0, null)]
    [InlineData(KdfParameters.Pbkdf2Sha256, 10_000_001, null)]
    [InlineData(KdfParameters.Pbkdf2Sha256, 600_000, "AAAA")]
    [InlineData(KdfParameters.Pbkdf2Sha256, 600_000, "not base64!")]
    async Task should_refuse_reading_writing_and_rotating_and_leave_the_file_unchanged(string algorithm, int iterations, string? salt)
    {
        WriteStore("production", "pass", iterations, algorithm, salt);
        var document = _environments.Load("production");
        document.Config["secret"] = new ConfigEntry(ConfigEntryKind.Secure, Convert.ToBase64String(new byte[64]));
        _environments.Save("production", document);
        var before = FileText("production");
        var environment = ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("pass", "new"));

        var write = await Catch.Exception(() => environment.SetAsync("key", "value", secret: true));
        var rotate = await Catch.Exception(() => environment.ChangePassphraseAsync());
        var read = await Catch.Exception(() => ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("pass")).GetValueAsync("secret"));

        write.ShouldBeOfExactType<EnvironmentException>();
        rotate.ShouldBeOfExactType<EnvironmentException>();
        FileText("production").ShouldEqual(before);
        read.ShouldBeOfExactType<EnvironmentException>();
    }
}
