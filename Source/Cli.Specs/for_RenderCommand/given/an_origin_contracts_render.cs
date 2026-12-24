// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.for_RenderCommand.given;

/// <summary>
/// Base context with an origin contracts project and manifest on disk, and substituted planning and publication.
/// </summary>
public class an_origin_contracts_render : a_check_command
{
    protected const string Project = "Shipping/Shipping.Events.Contracts.csproj";
    protected const string Manifest = "Shipping/Shipping.Events.Contracts.json";
    protected const string Value = $"{Project}={Manifest}";

    void Establish()
    {
        _settings.Check = false;
        _command = new RenderCommand(_planning, _publication);
        Write(Project, "<Project />");
        Write(Manifest, """{"version":1,"eventStore":"shipping","project":"Shipping.Events.Contracts.csproj","types":[],"events":[]}""");
    }

    protected void Write(string path, string content) => Write(path, Encoding.UTF8.GetBytes(content));

    protected void Write(string path, byte[] content)
    {
        var file = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
    }
}
