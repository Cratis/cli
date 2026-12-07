// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Chronicle.CheckRelease;

namespace Cratis.Cli.for_CheckReleaseCommand.when_checking;

public class and_the_schema_check_fails_on_the_server : given.a_release_target
{
    const string ServerDetail = "Internal schema check detail";
    readonly Guid _correlationId = Guid.NewGuid();

    async Task Because()
    {
        _schemaResult.CorrelationId = _correlationId;
        _schemaResult.ExceptionMessages = [ServerDetail];
        await Check();
    }

    [Fact] void should_report_the_schemas_as_unknown() => Schemas.Verdict.ShouldEqual(CompatibilityVerdict.Unknown);
    [Fact] void should_report_that_the_check_failed() => Schemas.Actual.ShouldContain("could not complete the check");
    [Fact] void should_include_the_correlation_id() => Schemas.Actual.ShouldContain(_correlationId.ToString());
    [Fact] void should_not_expose_server_error_details() => Schemas.Actual.ShouldNotContain(ServerDetail);
}
