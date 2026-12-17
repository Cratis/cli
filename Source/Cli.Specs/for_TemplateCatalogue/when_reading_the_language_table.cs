// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;

namespace Cratis.Cli.for_TemplateCatalogue;

public class when_reading_the_language_table : Specification
{
    [Fact]
    void should_carry_the_four_languages() =>
        TemplateCatalogue.Languages.Select(language => language.Language).ShouldContainOnly(["csharp", "kotlin", "java", "typescript"]);

    [Fact]
    void should_publish_csharp_with_the_cratis_template() =>
        TemplateCatalogue.FindLanguage("csharp").DefaultTemplate.ShouldEqual("cratis");

    [Fact]
    void should_default_kotlin_to_cratis() =>
        TemplateCatalogue.FindLanguage("kotlin").DefaultTemplate.ShouldEqual("cratis");

    [Fact]
    void should_default_java_to_cratis() =>
        TemplateCatalogue.FindLanguage("java").DefaultTemplate.ShouldEqual("cratis");

    [Fact]
    void should_publish_every_language() =>
        TemplateCatalogue.Languages.Where(language => language.IsPublished)
            .Select(language => language.Language).ShouldContainOnly(["csharp", "kotlin", "java", "typescript"]);

    [Fact]
    void should_keep_the_legacy_lockstep_packages() =>
        TemplateCatalogue.PinnedPackages.ShouldContainOnly(
            ["Cratis.Templates", "Cratis.Templates.Kotlin", "Cratis.Templates.Java"]);

    [Fact]
    void should_use_only_the_legacy_packages_without_a_catalog() =>
        TemplateSetCatalog.BuiltIn.Packages.ShouldContainOnly(
            ["Cratis.Templates", "Cratis.Templates.Kotlin", "Cratis.Templates.Java"]);

    [Fact]
    void should_look_languages_up_case_insensitively() =>
        TemplateCatalogue.FindLanguage("CSHARP").ShouldNotBeNull();
}
