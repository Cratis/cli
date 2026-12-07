// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_resuming_an_interrupted_cleanup : given.a_key_vault_move
{
    ProjectEnvironment _otherEnvironment;

    async Task Establish()
    {
        await Create("azurekeyvault://old-vault");
        _destination = new InMemoryKeyVault();
        _access.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(new InvalidOperationException()));
        await Move("azurekeyvault://new-vault");
        _access.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => _source.DeleteAsync(call.ArgAt<string>(0), call.ArgAt<CancellationToken>(1)));
        _otherEnvironment = ProjectEnvironment.Create(_environments, "other", "azurekeyvault://new-vault", PassphraseSources.Fixed("p"), keyVault: _access);
    }

    Task Because() => _otherEnvironment.SetAsync("plain", "x", secret: false);

    [Fact] void should_remove_the_old_entry() => _source.Values.ContainsKey(_reference).ShouldBeFalse();
    [Fact] void should_preserve_the_new_entry() => _destination.Values[_reference].ShouldEqual(Value);
    [Fact] void should_clear_the_journal() => File.Exists(JournalPath).ShouldBeFalse();
}
