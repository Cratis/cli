// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

[Collection(EnvironmentSpecsCollection.Name)]
public class when_replacing_a_secret_another_key_uses : given.a_vault_move
{
    async Task Establish()
    {
        await Create("hashivault://vault.example.com/secret/cratis");
        await PointKeyAtAnotherKeysEntry();
    }

    string _otherResolved;

    async Task Because()
    {
        await _environment.SetAsync(Key, Value, secret: true);
        _otherResolved = await _environment.GetValueAsync(OtherKey);
    }

    [Fact] void should_keep_the_entry_the_other_key_uses() => _vault.Values.ContainsKey(_sharedLocation).ShouldBeTrue();
    [Fact] void should_not_delete_any_entry() => _vault.Deletes.Count.ShouldEqual(0);
    [Fact] void should_still_read_the_other_key() => _otherResolved.ShouldEqual(OtherValue);
}
