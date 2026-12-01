// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.PostActions;
using Cratis.Templating.Specs.for_PostActionRunner.given;

namespace Cratis.Templating.Specs.for_PostActionRunner;

public class when_a_script_writes_more_than_a_pipe_buffer : a_runner
{
    public static bool NonWindows => !OperatingSystem.IsWindows();

    PostActionResult _succeeded = null!;
    PostActionResult _failed = null!;

    async Task<PostActionResult> Script(string script) => await RunScript.Run(
        Action("3A7C4B45-1F5D-4A30-959A-51B88E82B5D2", args: new Dictionary<string, string>
        {
            ["executable"] = "/bin/sh",
            ["args"] = $"-c \"{script}\""
        }),
        ResultFor(Path.GetTempPath()),
        ScriptPolicy.Allow,
        CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));

    async Task Because()
    {
        _succeeded = await Script("head -c 300000 /dev/zero | tr '\\0' e >&2; echo done");
        _failed = await Script("head -c 300000 /dev/zero | tr '\\0' o; echo broken >&2; exit 4");
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_succeed_when_only_the_error_stream_is_chatty() => _succeeded.Outcome.ShouldEqual(PostActionOutcome.Succeeded);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_keep_the_output_of_a_success() => _succeeded.Message.ShouldContain("done");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_fail_with_the_exit_code_when_the_output_stream_is_chatty() => _failed.Message.ShouldContain("exited with 4");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_prefer_the_error_stream_in_a_failure() => _failed.Message.ShouldContain("broken");
}
