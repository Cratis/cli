// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application.given;

public class a_customized_application : for_ScreenplayPlanning.when_planning_scopes.given.a_scoped_model
{
    protected const string UserProgram = "// user edited host";

    void Establish()
    {
        var plan = Plan().GetAwaiter().GetResult();
        Publish(plan).GetAwaiter().GetResult();
    }

    protected string PathOf(string relative) => Path.Combine(_destination, relative);

    protected void Edit(string relative, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(relative))!);
        File.WriteAllText(PathOf(relative), content);
    }

    protected void ChangeModel() =>
        File.AppendAllText(_taskFile, "\n    slice StateChange RenameTask\n      command RenameTask\n        taskId Uuid identifier\n        title String\n        produces TaskRenamed\n          for taskId\n          title = title\n      event TaskRenamed\n        title String\n");

    private protected async Task<ArtifactPublicationResult> Publish(bool keep, bool force = false)
    {
        var plan = await Plan();
        return await _publisher.Publish(Request(plan) with { KeepScaffoldEdits = keep, Force = force }, CancellationToken.None);
    }

    private protected async Task<ArtifactPublicationCheckResult> Check(bool keep)
    {
        var plan = await Plan();
        return await _publisher.Check(Request(plan) with { KeepScaffoldEdits = keep }, CancellationToken.None);
    }

    protected string[] Snapshot() =>
        [.. Directory.EnumerateFiles(_destination, "*", SearchOption.AllDirectories)
            .Select(path => $"{Path.GetRelativePath(_destination, path)}:{Convert.ToHexString(File.ReadAllBytes(path))}").Order(StringComparer.Ordinal)];
}
