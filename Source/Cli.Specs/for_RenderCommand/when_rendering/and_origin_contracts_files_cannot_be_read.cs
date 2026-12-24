// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_origin_contracts_files_cannot_be_read : given.an_origin_contracts_render
{
    readonly Dictionary<string, (int ExitCode, string Output)> _results = [];

    void Establish()
    {
        Write("Shipping/invalid.json", [0xff, 0xfe]);
        Directory.CreateDirectory(Path.Combine(_folder, "Shipping", "directory.json"));
    }

    async Task Because()
    {
        foreach (var value in new[] { $"{Project}=Shipping/missing.json", $"Shipping/Missing.csproj={Manifest}", $"{Project}=Shipping/invalid.json", $"{Project}=Shipping/directory.json" })
        {
            _settings.OriginContracts = [value];
            var (exitCode, stdout, stderr) = await Capture();
            _results[value] = (exitCode, stdout + stderr);
        }
    }

    [Theory]
    [InlineData($"{Project}=Shipping/missing.json", ExitCodes.NotFound)]
    [InlineData($"Shipping/Missing.csproj={Manifest}", ExitCodes.NotFound)]
    [InlineData($"{Project}=Shipping/invalid.json", ExitCodes.ValidationError)]
    [InlineData($"{Project}=Shipping/directory.json", ExitCodes.ValidationError)]
    public void should_refuse_quoting_the_typed_value(string value, int exitCode)
    {
        _results[value].ExitCode.ShouldEqual(exitCode);
        _results[value].Output.ShouldContain(value);
        _results[value].Output.ShouldContain("CLI-RENDER-040");
    }
}
