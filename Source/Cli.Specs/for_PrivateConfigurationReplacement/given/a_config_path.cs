// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.given;

public class a_config_path : Specification
{
    protected const string Original = "{\"activeContext\":\"original\"}";
    protected const string Replacement = "replacement";

    protected string _directory = null!;
    protected string _path = null!;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory("cratis-private-config-").FullName;
        _path = Path.Combine(_directory, "config.json");
    }

    void Destroy() => Directory.Delete(_directory, recursive: true);

    protected void Save() => new CliConfiguration { ActiveContext = Replacement }.Save(_path);

    protected string? ReadContext() => JsonSerializer.Deserialize<CliConfiguration>(File.ReadAllText(_path), JsonSerializerOptions.Web)!.ActiveContext;

    protected void ShouldLeaveOnlyTheConfiguration() => Directory.GetFileSystemEntries(_directory).ShouldContainOnly([_path]);
}
