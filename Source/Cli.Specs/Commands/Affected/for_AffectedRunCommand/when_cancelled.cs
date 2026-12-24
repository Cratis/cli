// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected.for_AffectedRunCommand;

public class when_cancelled : Specification
{
    [Fact]
    async Task should_return_the_interrupt_exit_code()
    {
        var code = await new AffectedRunCommand().ExecuteAsync(null!, new(), new CancellationToken(canceled: true));
        code.ShouldEqual(130);
    }
}
