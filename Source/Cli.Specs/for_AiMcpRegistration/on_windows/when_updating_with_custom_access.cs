// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.AccessControl;
using System.Security.Principal;

#pragma warning disable CA1416 // Facts run only on Windows; Because returns early elsewhere.

namespace Cratis.Cli.for_AiMcpRegistration.on_windows;

public class when_updating_with_custom_access : given.a_screenplay_corpus
{
    string[] _entries = [];
    bool _protected;

    void Establish()
    {
        if (!OperatingSystem.IsWindows()) return;
        var broad = new DirectoryInfo(_project).GetAccessControl();
        broad.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.Read, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(_project).SetAccessControl(broad);
        Write(".mcp.json", """{"mcpServers":{"other":{"command":"user-tool"}}}""");
        using var identity = WindowsIdentity.GetCurrent();
        var restricted = new FileSecurity();
        restricted.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        restricted.AddAccessRule(new FileSystemAccessRule(identity.User, FileSystemRights.FullControl, AccessControlType.Allow));
        new FileInfo(ProjectFile(".mcp.json")).SetAccessControl(restricted);
        _entries = Entries();
        _protected = true;
    }

    void Because()
    {
        if (OperatingSystem.IsWindows()) Install();
    }

    [for_DesktopMcp.given.windows_only.Fact] void should_register_the_server() => Read(".mcp.json")["mcpServers"]["screenplay"].ShouldNotBeNull();
    [for_DesktopMcp.given.windows_only.Fact] void should_not_widen_the_access() => Entries().ShouldContainOnly(_entries);
    [for_DesktopMcp.given.windows_only.Fact] void should_keep_inheritance_protection() => new FileInfo(ProjectFile(".mcp.json")).GetAccessControl().AreAccessRulesProtected.ShouldEqual(_protected);

    string[] Entries() => OperatingSystem.IsWindows()
        ? [.. new FileInfo(ProjectFile(".mcp.json")).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Select(rule => $"{rule.IdentityReference}:{rule.FileSystemRights}:{rule.AccessControlType}").Order(StringComparer.Ordinal)]
        : [];
}
