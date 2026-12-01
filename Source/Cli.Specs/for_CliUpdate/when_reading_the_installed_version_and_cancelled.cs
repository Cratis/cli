// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CliUpdate;

public class when_reading_the_installed_version_and_cancelled : Specification
{
    Exception? _exception;
    string? _failed;

    async Task Because()
    {
        try
        {
            await CliUpdate.GetInstalledVersion(CliUpdateStrategy.Homebrew, null, (_, _) => throw new OperationCanceledException(), CancellationToken.None);
        }
        catch (Exception exception)
        {
            _exception = exception;
        }

        _failed = await CliUpdate.GetInstalledVersion(CliUpdateStrategy.Homebrew, null, (_, _) => throw new InvalidOperationException(), CancellationToken.None);
    }

    [Fact] void should_propagate_the_cancellation() => (_exception is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_still_treat_other_failures_as_unknown() => _failed.ShouldBeNull();
}
