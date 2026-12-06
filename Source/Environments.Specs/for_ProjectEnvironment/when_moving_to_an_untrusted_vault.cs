// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironment;

[Collection(EnvironmentSpecsCollection.Name)]
public class when_moving_to_an_untrusted_vault : given.a_vault_move
{
    Task Establish() => Create("hashivault://old.example.com/secret/cratis");

    [Fact]
    public async Task should_leave_the_environment_unchanged_without_contacting_either_server()
    {
        var before = FileText("production");
        var requests = _vault.Requests;
        var error = await Catch.Exception(() => _environment.ChangeSecretsProviderAsync(
            $"hashivault://{Guid.NewGuid():N}.example.test/secret/cratis", TestContext.Current.CancellationToken));

        error.ShouldBeOfExactType<EnvironmentException>();
        _vault.Requests.ShouldEqual(requests);
        FileText("production").ShouldEqual(before);
    }
}
