// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Screenplay.Semantics;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// The JSON form of the diff report: the library ModelDifference, camelCase, enums and identifiers as strings.
/// </summary>
internal static class ScreenplayModelDifferenceJson
{
    static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase),
            new IdentifierJson<SemanticId>(),
            new IdentifierJson<EventContractId>(),
            new IdentifierJson<DocumentId>()
        }
    };

    static readonly JsonSerializerOptions _compact = new(_options) { WriteIndented = false };

    internal static void Write(ScreenplayModelDifference report, TextWriter output, bool compact) =>
        output.WriteLine(JsonSerializer.Serialize(report, compact ? _compact : _options));

    sealed class IdentifierJson<T> : JsonConverter<T>
        where T : struct
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("The diff report is write-only.");

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    }
}
