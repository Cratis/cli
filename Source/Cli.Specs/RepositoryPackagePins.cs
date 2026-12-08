// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml.Linq;

namespace Cratis.Cli;

internal static class RepositoryPackagePins
{
    internal static string Stage => Read(FindRepositoryRoot())["StageVersion"];

    internal static Dictionary<string, string> Read(string root) => XDocument.Load(Path.Combine(root, "Directory.Packages.props"))
        .Descendants().Where(_ => _.Name.LocalName == "PropertyGroup")
        .SelectMany(_ => _.Elements())
        .ToDictionary(_ => _.Name.LocalName, _ => _.Value);

    internal static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Packages.props")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Directory.Packages.props was not found above the specification binaries.");
    }
}
