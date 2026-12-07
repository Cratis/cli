// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_RunCommand.when_verifying;

[Collection(CliSpecsCollection.Name)]
public class when_abandoned_work_faults : Specification
{
    [Theory]
    [InlineData(true, ExitCodes.Inconclusive)]
    [InlineData(false, ExitCodes.ServerError)]
    public async Task should_write_one_report_with_the_cancellation_exit(bool interrupted, int expectedExit)
    {
        using var interrupt = new CancellationTokenSource();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(interrupt.Token);
        using var release = new ManualResetEventSlim();
        using var ready = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new VerifyState(new RunSettings { Path = "." }, OutputFormats.JsonCompact);
        VerifyStep FaultAfterRelease()
        {
            started.SetResult();
            release.Wait(ready.Token);
            throw new InvalidOperationException("Worker fault");
        }

        var compile = state.Run("compile", () => state.Offload(FaultAfterRelease, budget.Token), interrupt.Token, budget.Token);

        try
        {
            await started.Task.WaitAsync(ready.Token);
            await (interrupted ? interrupt : budget).CancelAsync();
            await compile.WaitAsync(ready.Token);
        }
        finally
        {
            release.Set();
            await state.Cleanup();
        }

        await using var output = new StringWriter();
        var stdout = Console.Out;
        var result = state.Report(TimeSpan.Zero, 300);
        try
        {
            Console.SetOut(output);
            RunVerificationOutput.Write(state.Format, result);
        }
        finally
        {
            Console.SetOut(stdout);
        }

        result.ExitCode.ShouldEqual(expectedExit);
        using var report = JsonDocument.Parse(output.ToString());
        report.RootElement.GetProperty("failedStep").GetString().ShouldEqual("compile");
        report.RootElement.GetProperty("exitCode").GetInt32().ShouldEqual(expectedExit);
    }
}
