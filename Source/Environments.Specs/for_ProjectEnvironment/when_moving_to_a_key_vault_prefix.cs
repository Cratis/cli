// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

public class when_moving_to_a_key_vault_prefix : given.a_key_vault_move
{
    Task Establish() => Create("azurekeyvault://my-vault");
    Task Because() => Move("azurekeyvault://my-vault/team-a");

    [Fact] void should_store_the_prefixed_name() => _source.Values.Keys.Single().StartsWith("team-a-production-", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_delete_the_unprefixed_name() => _source.Values.ContainsKey(_reference).ShouldBeFalse();
    [Fact] void should_report_one_removal() => _environment.SecretsRemoved.ShouldEqual(1);
    [Fact] void should_resolve_the_secret_after_reopening() => _resolved.ShouldEqual(Value);
}
