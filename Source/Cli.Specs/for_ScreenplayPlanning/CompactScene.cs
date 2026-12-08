// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Cratis.Cli.for_ScreenplayPlanning;

/// <summary>
/// Reads the planned scene as compact JSON, so that specs assert on its content rather than on how Stage formats it.
/// </summary>
static class CompactScene
{
    public static string From(ScreenplayRenderPlan plan)
    {
        var bytes = plan.Artifacts.Artifacts.Single(_ => string.Equals(_.RelativePath, "scene.json", StringComparison.Ordinal)).Bytes.AsSpan();
        using var document = JsonDocument.Parse(bytes.ToArray());
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            document.RootElement.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
