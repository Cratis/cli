// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_changing_the_passphrase_without_secrets : a_temp_project
{
    string _before;
    Exception _wrongOld;
    string _afterWrongOld;
    KdfParameters _kdfAfter;
    string _saltBefore;
    string _saltAfter;
    Exception _newPassphraseWorks;

    async Task Because()
    {
        ProjectEnvironment.Create(_environments, "production", null, PassphraseSources.Fixed("old"), FastKdf);
        _before = FileText("production");
        _saltBefore = _environments.Load("production").EncryptionSalt;

        var wrong = ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("not the old one", "new"));
        _wrongOld = await Catch.Exception(() => wrong.ChangePassphraseAsync());
        _afterWrongOld = FileText("production");

        await ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("old", "new")).ChangePassphraseAsync();
        var after = _environments.Load("production");
        _kdfAfter = after.Kdf;
        _saltAfter = after.EncryptionSalt;
        _newPassphraseWorks = await Catch.Exception(() => ProjectEnvironment.Open(_environments, "production", PassphraseSources.Fixed("new")).ChangePassphraseAsync());
    }

    [Fact] void should_refuse_the_wrong_old_passphrase() => _wrongOld.ShouldBeOfExactType<InvalidPassphraseException>();
    [Fact] void should_leave_the_file_unchanged_when_refused() => _afterWrongOld.ShouldEqual(_before);
    [Fact] void should_write_the_default_cost() => _kdfAfter.ShouldEqual(KdfParameters.Default);
    [Fact] void should_write_a_new_salt() => _saltAfter.ShouldNotEqual(_saltBefore);
    [Fact] void should_verify_against_the_new_passphrase() => _newPassphraseWorks.ShouldBeNull();
}
