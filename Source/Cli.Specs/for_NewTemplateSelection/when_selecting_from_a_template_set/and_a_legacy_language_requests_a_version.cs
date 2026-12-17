// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;
using Cratis.Cli.for_TemplateInstaller.given;
using Cratis.Cli.Templates;

namespace Cratis.Cli.for_NewTemplateSelection.when_selecting_from_a_template_set;

public class and_a_legacy_language_requests_a_version : a_template_installer
{
    const string ExactVersion = "1.10.0";

    void Establish()
    {
        _source.Publish(ExactVersion, """{ "minimumCliVersion": "3.0.0" }""");
        _source.Cache("1.9.0", "Cratis.Templates");
        _source.Cache(ExactVersion, "Cratis.Templates.Kotlin", "Cratis.Templates.Java");
    }

    [Theory]
    [InlineData("csharp", ExactVersion)]
    [InlineData("kotlin", ExactVersion)]
    [InlineData("java", ExactVersion)]
    [InlineData("csharp", "*")]
    [InlineData("kotlin", "*")]
    [InlineData("java", "*")]
    async Task should_use_the_requested_version_without_acquiring_a_template_set(string language, string version)
    {
        var settings = new NewSettings { Language = language, Version = version };
        var selection = await NewTemplateSelection.Select(settings, _installer);
        var packageId = LanguageSelection.Resolve(language).PackageId!;

        NewTemplateSelection.PackageProblem(settings, selection, packageId).ShouldBeNull();
        NewTemplateSelection.VersionFor(selection, packageId).ShouldEqual(version);
        _source.Acquired.ShouldBeEmpty();
    }
}
