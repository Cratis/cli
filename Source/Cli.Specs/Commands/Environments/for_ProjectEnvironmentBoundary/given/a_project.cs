// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments;

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary.given;

internal sealed class a_project : IDisposable
{
    internal const string Name = "staging";
    internal const string Sentinel = "config:\n  greeting: outside\n";

    readonly string _workspace = Path.Combine(Path.GetTempPath(), $"cratis-environment-{Guid.NewGuid():N}");

    internal a_project()
    {
        Directory.CreateDirectory(Root);
        Project = ProjectEnvironments.ForProject(Root);
        Directory.CreateDirectory(OutsideStore);
        File.WriteAllText(OutsideFile, Sentinel);
    }

    internal ProjectEnvironments Project { get; }
    internal string Root => Path.Combine(_workspace, "project");
    internal string Outside => Path.Combine(_workspace, "outside");
    internal string OutsideStore => Path.Combine(Outside, "environments");
    internal string OutsideFile => Path.Combine(OutsideStore, Name + ".yaml");
    internal string IgnoreFile => Path.Combine(Root, ".gitignore");

    public void Dispose() => Directory.Delete(_workspace, recursive: true);
}
