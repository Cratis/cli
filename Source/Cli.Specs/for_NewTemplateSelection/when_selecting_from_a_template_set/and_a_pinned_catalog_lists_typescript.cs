// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;
using Cratis.Cli.for_TemplateInstaller.given;
using Cratis.Cli.Templates;

namespace Cratis.Cli.for_NewTemplateSelection.when_selecting_from_a_template_set;

public class and_a_pinned_catalog_lists_typescript : a_template_installer
{
    const string Version = "1.11.0";
    const string TypeScriptPackage = "Cratis.Templates.TypeScript";
    readonly NewSettings _settings = new() { Language = "typescript", Version = Version };
    TemplateSelection _selection;

    void Establish()
    {
        Install("1.10.0");
        _source.Publish(Version, """{ "packages": ["Cratis.Templates.TypeScript"] }""");
    }

    async Task Because() => _selection = await NewTemplateSelection.Select(_settings, _installer);

    [Fact] void should_make_typescript_available() => NewTemplateSelection.PackageProblem(_settings, _selection, TypeScriptPackage).ShouldBeNull();
    [Fact] void should_acquire_typescript_at_the_requested_set_version() => NewTemplateSelection.VersionFor(_selection, TypeScriptPackage).ShouldEqual(Version);
    [Fact] void should_keep_the_previously_installed_set() => Installed.Version.ShouldEqual("1.10.0");
}
