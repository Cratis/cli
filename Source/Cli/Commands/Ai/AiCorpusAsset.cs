// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>A file selected for installation, sourced from the corpus or generated from the selection.</summary>
/// <param name="Path">The absolute source path, or <see langword="null"/> for generated content.</param>
/// <param name="Destination">The path relative to the managed root.</param>
/// <param name="Source">The corpus-relative source recorded in the managed marker.</param>
record AiCorpusAsset(string? Path, string Destination, string Source)
{
    internal bool Vendored { get; init; }

    internal static AiCorpusAsset Generated(string destination, string content) => new GeneratedAsset(destination, content);

    internal virtual string ReadContent()
    {
        if (Vendored && AiPluginSource.IsLink(new FileInfo(Path!)))
        {
            throw new AiMcpConfigurationInvalid($"Plugin file '{Source}' became a link; links are not installed.");
        }
        return File.ReadAllText(Path!);
    }

    sealed record GeneratedAsset(string Destination, string Content) : AiCorpusAsset(null, Destination, Destination)
    {
        internal override string ReadContent() => Content;
    }
}
