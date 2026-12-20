// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Collects the installed skills' credit files into one managed notice.</summary>
static class AiThirdPartyNotices
{
    internal const string Destination = "THIRD-PARTY-NOTICES.md";
    const string License = "LICENSE";

    internal static AiCorpusAsset[] Consolidate(DirectoryInfo corpus, IEnumerable<AiCorpusAsset> assets)
    {
        var installable = new List<AiCorpusAsset>();
        var credits = new List<Credit>();
        foreach (var asset in assets)
        {
            if (FindCredit(asset) is { } credit) credits.Add(credit);
            else installable.Add(asset);
        }

        if (credits.Count == 0) return [.. installable];

        var corpusLicense = ReadCorpusLicense(corpus);
        var body = new StringBuilder();
        foreach (var skill in credits.OrderBy(credit => credit.Asset.Destination, StringComparer.Ordinal)
            .GroupBy(credit => credit.Skill, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            AppendSkill(body, skill, corpusLicense);
        }
        if (body.Length > 0) installable.Add(AiCorpusAsset.Generated(Destination, $"# Third-party notices\n{body}"));
        return [.. installable];
    }

    static Credit? FindCredit(AiCorpusAsset asset)
    {
        var parts = asset.Destination.Split('/');
        var skill = parts switch
        {
            ["skills", _, ..] => 1,
            ["harnesses", _, "skills", _, ..] => 3,
            _ => -1
        };
        return skill >= 0 && CreditKindOf(parts.AsSpan(skill + 1)) is { } kind ? new(parts[skill], kind, asset) : null;
    }

    static CreditKind? CreditKindOf(ReadOnlySpan<string> path) => path switch
    {
        [License] => CreditKind.License,
        ["references", "provenance.md"] => CreditKind.Provenance,
        _ => null
    };

    static void AppendSkill(StringBuilder body, IGrouping<string, Credit> skill, string? corpusLicense)
    {
        var licenses = CreditText(skill, CreditKind.License);
        var provenance = CreditText(skill, CreditKind.Provenance);
        if (provenance.Length == 0 && RepeatsCorpusLicense(licenses, corpusLicense)) return;

        body.Append("\n## ").Append(skill.Key).Append('\n');
        foreach (var text in licenses.Concat(provenance)) AppendVerbatim(body, text);
    }

    static string[] CreditText(IEnumerable<Credit> credits, CreditKind kind) =>
        [.. credits.Where(credit => credit.Kind == kind).Select(credit => credit.Asset.ReadContent()).Distinct(StringComparer.Ordinal)];

    static bool RepeatsCorpusLicense(string[] licenses, string? corpusLicense) =>
        corpusLicense is not null && licenses.All(text => NormalizeLicense(text) == corpusLicense);

    static void AppendVerbatim(StringBuilder notices, string text)
    {
        // Keep headings and other Markdown in the credit from changing the surrounding skill sections.
        var fence = "```";
        while (text.Contains(fence, StringComparison.Ordinal)) fence += fence;
        notices.Append('\n').Append(fence).Append('\n').Append(text).Append('\n').Append(fence).Append('\n');
    }

    static string? ReadCorpusLicense(DirectoryInfo corpus)
    {
        var file = new FileInfo(Path.Combine(corpus.FullName, License));
        try
        {
            if (!file.Exists || file.LinkTarget is not null) return null;
            var license = NormalizeLicense(File.ReadAllText(file.FullName));
            return license.Length > 0 ? license : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // If the original is unavailable for comparison, retain every credit.
            return null;
        }
    }

    static string NormalizeLicense(string text) => string.Join('\n', text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n')
        .Split('\n').Select(line => line.TrimEnd())).TrimEnd('\n');

    enum CreditKind
    {
        License,
        Provenance
    }

    readonly record struct Credit(string Skill, CreditKind Kind, AiCorpusAsset Asset);
}
