// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateInstaller.when_ensuring_installed;

public class and_the_catalog_lists_typescript : given.a_template_installer
{
    const string Version = "1.11.0";
    const string TypeScriptPackage = "Cratis.Templates.TypeScript";
    static readonly string[] _packages = ["Cratis.Templates", "Cratis.Templates.Kotlin", "Cratis.Templates.Java", TypeScriptPackage];

    void Establish() => _source.Publish(Version,
        """{ "packages": ["Cratis.Templates", "Cratis.Templates.Kotlin", "Cratis.Templates.Java", "Cratis.Templates.TypeScript"] }""",
        _packages);

    async Task Because() => await _installer.EnsureInstalled();

    [Fact] void should_acquire_all_four_packages_at_the_same_version() =>
        _source.Acquired.ShouldContainOnly(_packages.Select(package => (PackageId: package, Version)));

    [Fact] void should_record_typescript_as_part_of_the_installed_set() => Installed.Packages.ShouldContain(TypeScriptPackage);
}
