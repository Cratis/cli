// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Cli.for_SpecsCommand.given;

/// <summary>
/// Wraps the embedded Screenplay MCP so a spec can see what the command asked it and choose what its catalog advertises.
/// </summary>
/// <param name="advertisesVerbose">Whether the run-specifications tool is listed with a verbose parameter.</param>
public sealed class a_recording_screenplay_runner(bool advertisesVerbose) : IScreenplayMcpRunner
{
    /// <summary>
    /// Gets every request the command sent, as the JSON it sent.
    /// </summary>
    public List<JsonObject> Requests { get; } = [];

    /// <summary>
    /// Gets the arguments of each run-specifications call.
    /// </summary>
    public IEnumerable<JsonObject> RunPages => Requests
        .Where(request => request["method"]?.GetValue<string>() == "tools/call" && request["params"]?["name"]?.GetValue<string>() == "run-specifications")
        .Select(request => request["params"]!["arguments"]!.AsObject());

    /// <inheritdoc/>
    public void Run(string? root, TextReader input, TextWriter output) =>
        new ScreenplayMcpRunner().Run(root, new Tap(input, Requests), new Catalog(output, advertisesVerbose));

    sealed class Tap(TextReader inner, List<JsonObject> requests) : TextReader
    {
        string _line = string.Empty;
        int _index;

        public override int Read()
        {
            if (_index == _line.Length)
            {
                var next = inner.ReadLine();
                if (next is null) return -1;
                var request = JsonNode.Parse(next)!.AsObject();
                requests.Add((JsonObject)request.DeepClone());

                // The pinned evaluator predates the verbose parameter, so the request it receives omits it.
                request["params"]?["arguments"]?.AsObject().Remove("verbose");
                _line = request.ToJsonString() + "\n";
                _index = 0;
            }

            return _line[_index++];
        }
    }

    sealed class Catalog(TextWriter inner, bool advertisesVerbose) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void WriteLine(string? value)
        {
            var response = value is null ? null : JsonNode.Parse(value);
            if (response?["result"]?["tools"] is JsonArray tools)
            {
                var properties = tools.Single(tool => tool?["name"]?.GetValue<string>() == "run-specifications")!["inputSchema"]!["properties"]!.AsObject();
                properties.Remove("verbose");
                if (advertisesVerbose) properties["verbose"] = new JsonObject { ["type"] = "boolean" };
                value = response.ToJsonString();
            }

            inner.WriteLine(value);
        }
    }
}
