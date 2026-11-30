// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.for_RenameScreenplayCommand;

public class when_renaming_a_referenced_event : given.a_model_folder
{
    byte[] _catalogAfter;
    JsonElement _summary;
    WorkspaceSyntaxEntry _event;
    string? _beforeId;
    string? _beforeContractId;
    ScreenplayWorkspace _reopened;

    async Task Because()
    {
        var before = ScreenplayModelSource.Load(_root).Workspace;
        var original = WorkspaceSyntaxIndex.Create(before).Entries.Single(entry => entry.Kind == "EventSyntax");
        _beforeId = original.SemanticId?.ToString();
        _beforeContractId = original.EventContractId?.ToString();
        await Run("rename", EventAddress, RenamedEvent, "--kind", "eVeNtCoNtRaCt", "-o", "json-compact");
        _catalogAfter = await File.ReadAllBytesAsync(_catalog, TestContext.Current.CancellationToken);
        _summary = JsonElement.Parse(_output);
        _reopened = Reopen();
        _event = WorkspaceSyntaxIndex.Create(_reopened).Entries.Single(entry => entry.Kind == "EventSyntax");
    }

    [Fact] void should_apply() => _exitCode.ShouldEqual(0);
    [Fact] void should_update_the_separate_reference_file() => File.ReadAllText(_rootFile).ShouldContain("produces ProjectEnrolled");
    [Fact] void should_update_the_declaration() => File.ReadAllText(_eventsFile).ShouldContain("event ProjectEnrolled");
    [Fact] void should_pin_the_original_stored_type() => File.ReadAllText(_eventsFile).ShouldContain("id \"ProjectRegistered\"");
    [Fact] void should_keep_the_original_semantic_identity() => _event.SemanticId?.ToString().ShouldEqual(_beforeId);
    [Fact] void should_keep_the_original_event_contract_id() => _event.EventContractId?.ToString().ShouldEqual(_beforeContractId);
    [Fact] void should_report_the_original_identity() => _summary.GetProperty("semanticId").GetString().ShouldEqual(_beforeId);
    [Fact] void should_report_the_persisted_revision() => _reopened.IdentityCatalog.Revision.ToString().ShouldEqual(_summary.GetProperty("catalogRevision").GetString());
    [Fact] void should_leave_the_catalog_unchanged_on_reopen() => File.ReadAllBytes(_catalog).SequenceEqual(_catalogAfter).ShouldBeTrue();
}
