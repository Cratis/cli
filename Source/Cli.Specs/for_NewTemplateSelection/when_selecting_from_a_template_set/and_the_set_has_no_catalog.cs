// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;
using Cratis.Cli.for_TemplateInstaller.given;
using Cratis.Cli.Templates;
using Cratis.Templating;
using Cratis.Templating.Packages;

namespace Cratis.Cli.for_NewTemplateSelection.when_selecting_from_a_template_set;

public class and_the_set_has_no_catalog : a_template_installer
{
    const string Version = "1.10.0";
    const string TypeScriptPackage = "Cratis.Templates.TypeScript";

    void Establish()
    {
        Install(Version);
        _source.Offline = true;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Version)]
    async Task should_explain_how_to_get_typescript(string? version)
    {
        var settings = new NewSettings { Language = "TypeScript", Version = version };
        var selection = await NewTemplateSelection.Select(settings, _installer);
        var problem = NewTemplateSelection.PackageProblem(settings, selection, LanguageSelection.Resolve(settings.Language).PackageId);

        problem.ShouldContain(TypeScriptPackage);
        problem.ShouldContain("catalog");
        problem.ShouldContain("cratis update");
    }

    [Theory]
    [InlineData("csharp")]
    [InlineData("kotlin")]
    [InlineData("java")]
    async Task should_keep_the_legacy_languages_available_offline(string language)
    {
        var settings = new NewSettings { Language = language };
        var selection = await NewTemplateSelection.Select(settings, _installer);
        var packageId = LanguageSelection.Resolve(language).PackageId!;

        NewTemplateSelection.PackageProblem(settings, selection, packageId).ShouldBeNull();
        NewTemplateSelection.VersionFor(selection, packageId).ShouldEqual(Version);
    }

    [Fact]
    async Task should_not_offer_a_bundled_typescript_member_in_the_wizard()
    {
        var settings = new NewSettings();
        var selection = await NewTemplateSelection.Select(settings, _installer);
        var manifest = new TemplateConfig
        {
            Identity = TypeScriptPackage,
            Name = "Cratis TypeScript",
            ShortName = "cratis",
            Tags = new Dictionary<string, string> { ["language"] = "TypeScript" }
        };
        var bundledTemplate = new DiscoveredTemplate(manifest, "/templates/cratis");

        NewTemplateSelection.IncludesTemplate(settings, selection, bundledTemplate).ShouldBeFalse();
    }
}
