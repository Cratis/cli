// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Screenplay;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.for_OmittedOriginContracts;

public class when_checking : Specification
{
    const string Shipping = "../Shipping/Shipping.Events.Contracts/Shipping.Events.Contracts.csproj";
    const string Ordering = "../Ordering/Ordering.Events.Contracts/Ordering.Events.Contracts.csproj";
    string _folder = null!;

    void Establish() => _folder = Directory.CreateTempSubdirectory("cratis-omitted-origins-").FullName;

    void Destroy() => Directory.Delete(_folder, true);

    [Fact]
    public async Task should_name_only_the_origin_that_was_left_out()
    {
        var warning = (await Check(Project(Shipping, Ordering), Shipping)).Single();

        warning.Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Warning);
        warning.Message.ShouldContain(Ordering);
        warning.Message.Contains(Shipping, StringComparison.Ordinal).ShouldBeFalse();
    }

    [Fact] public async Task should_accept_an_origin_that_moved() => (await Check(Project(Shipping), "../../Elsewhere/Shipping.Events.Contracts.csproj")).ShouldBeEmpty();
    [Fact] public async Task should_ignore_the_contracts_project_of_the_application_itself() => (await Check(Project("Billing.Events.Contracts/Billing.Events.Contracts.csproj"))).ShouldBeEmpty();
    [Fact] public async Task should_ignore_other_project_references() => (await Check(Project("../Shared/Shared.csproj"))).ShouldBeEmpty();
    [Fact] public async Task should_ignore_a_project_file_that_cannot_be_parsed() => (await Check("<Project")).ShouldBeEmpty();
    [Fact] public async Task should_ignore_a_missing_project_file() => (await OmittedOriginContracts.Check(_folder, "Billing", [], CancellationToken.None)).ShouldBeEmpty();

    static string Project(params string[] references) =>
        $"<Project><ItemGroup>{string.Concat(references.Select(reference => $"<ProjectReference Include=\"{reference}\" />"))}</ItemGroup></Project>";

    async Task<IEnumerable<ScreenplayDiagnostic>> Check(string project, params string[] imports)
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "Billing.csproj"), project);
        return await OmittedOriginContracts.Check(_folder, "Billing", [.. imports.Select(import => new OriginContractsImport(import, "{}"))], CancellationToken.None);
    }
}
