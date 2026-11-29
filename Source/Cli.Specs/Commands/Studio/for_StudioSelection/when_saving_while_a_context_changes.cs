// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Context;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioSelection;

[Collection(CliSpecsCollection.Name)]
public class when_saving_while_a_context_changes : Cli.given.a_temp_config_directory
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_keep_both_the_context_change_and_the_studio_selection(bool switchContext)
    {
        var binding = an_oauth_server.Binding;
        var candidate = new StudioConfiguration { Url = binding.StudioUrl, Organization = binding.Organization, BuilderId = "new-builder" };
        new CliConfiguration
        {
            ActiveContext = "dev",
            Contexts = new Dictionary<string, CliContext> { ["dev"] = new(), ["prod"] = new() }
        }.Save();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var reloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishPublishing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var selection = new StudioSelection(CliConfiguration.Load(), candidate)
        {
            Cleanup = (_, ct) =>
            {
                reloaded.SetResult();
                return finishPublishing.Task.WaitAsync(ct);
            }
        };
        await selection.Stage(deadline.Token);
        var grants = await an_oauth_server.Seed();
        var publish = selection.Publish((binding, grants, null), deadline.Token);
        await reloaded.Task.WaitAsync(deadline.Token);

        const string server = "chronicle://dev:35000";
        var change = switchContext
            ? new SetContextCommand().ExecuteAsync(null!, new ContextNameSettings { Name = "prod" }, deadline.Token)
            : new SetValueCommand().ExecuteAsync(null!, new SetValueSettings { Key = "server", Value = server }, deadline.Token);
        finishPublishing.SetResult();
        await publish;
        (await change).ShouldEqual(ExitCodes.Success);

        var saved = CliConfiguration.Load();
        saved.Studio!.BuilderId.ShouldEqual(candidate.BuilderId);
        saved.Studio.McpUrl.ShouldEqual(binding.Resource);
        saved.ActiveContext.ShouldEqual(switchContext ? "prod" : "dev");
        if (!switchContext) saved.Contexts["dev"].Server.ShouldEqual(server);
    }
}
