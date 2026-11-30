// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.Packages;

/// <summary>
/// Applies validated configuration files from lowest to highest precedence, retaining the file of each definition.
/// </summary>
sealed class NuGetConfigState
{
    readonly Dictionary<string, Source> _sources = [with(StringComparer.OrdinalIgnoreCase)];
    readonly HashSet<string> _disabled = [with(StringComparer.OrdinalIgnoreCase)];
    bool _sourcesConfigured;

    internal Dictionary<string, Credential> Credentials { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    internal bool UseDefaultSource => !_sourcesConfigured && !_disabled.Contains("nuget.org");

    internal IEnumerable<Source> EnabledSources => _sources.Values
        .Where(source => !_disabled.Contains(source.Feed.Name))
        .OrderByDescending(source => source.Priority)
        .ThenBy(source => source.Position);

    internal void Apply(NuGetConfigPaths.Candidate file, NuGetConfigFile? configuration, int priority)
    {
        if (configuration is null)
        {
            // Rejected settings may have changed any inherited source. Keep only sources explicitly added above this layer.
            _sources.Clear();
            _disabled.Clear();
            Credentials.Clear();
            _sourcesConfigured = true;
            return;
        }

        ApplySources(configuration.Sources, file, priority);
        ApplyDisabled(configuration.Disabled);
        ApplyCredentials(configuration.Credentials, file);
    }

    void ApplySources(NuGetConfigFile.Section<string> section, NuGetConfigPaths.Candidate file, int priority)
    {
        if (section.ClearsInherited)
        {
            _sources.Clear();
        }
        _sourcesConfigured |= section.ClearsInherited || section.Entries.Count > 0;

        var position = 0;
        foreach (var (name, url) in section.Entries)
        {
            _sources[name] = new(new(name, url), file, priority, position++);
        }
    }

    void ApplyDisabled(NuGetConfigFile.Section<string> section)
    {
        if (section.ClearsInherited)
        {
            _disabled.Clear();
        }
        _disabled.UnionWith(section.Entries.Select(entry => entry.Key));
    }

    void ApplyCredentials(NuGetConfigFile.Section<NuGetConfigFile.CredentialValues> section, NuGetConfigPaths.Candidate file)
    {
        if (section.ClearsInherited)
        {
            Credentials.Clear();
        }
        foreach (var (name, values) in section.Entries)
        {
            Credentials[name] = new(file, values);
        }
        if (file.InsideCheckout && section.Entries.Count > 0)
        {
            Console.Error.WriteLine("Warning: NuGet user or machine config credentials were ignored because the config path crosses the source tree.");
        }
    }

    internal sealed record Source(NuGetFeed Feed, NuGetConfigPaths.Candidate File, int Priority, int Position);

    internal sealed record Credential(NuGetConfigPaths.Candidate File, NuGetConfigFile.CredentialValues Values);
}
