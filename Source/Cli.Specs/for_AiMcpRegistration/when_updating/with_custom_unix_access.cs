// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_DirectMcpRegistration.given;

#pragma warning disable CA1416 // Facts run only where Unix ACLs exist; Because returns early elsewhere.

namespace Cratis.Cli.for_AiMcpRegistration.when_updating;

public class with_custom_unix_access : given.a_screenplay_corpus
{
    string _path = string.Empty;
    string _acl = string.Empty;
    UnixFileMode _mode;
    string _alias = string.Empty;
    string _aliasAfterInstall = string.Empty;
    string _aclAfterInstall = string.Empty;

    void Establish()
    {
        if (OperatingSystem.IsWindows()) return;
        Write(".mcp.json", """{"mcpServers":{"other":{"command":"user-tool"}}}""");
        _path = ProjectFile(".mcp.json");
        File.SetUnixFileMode(_path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        if (OperatingSystem.IsMacOS()) unix_acl_tools.Run("/bin/chmod", "+a", "everyone allow readattr", _path);
        else unix_acl_tools.Run("setfacl", "-m", "u:daemon:---", _path);
        _alias = ProjectFile("same-inode.json");
        unix_acl_tools.Run("ln", _path, _alias);
        _acl = unix_acl_tools.Entries(_path);
        _mode = File.GetUnixFileMode(_path);
    }

    void Because()
    {
        if (OperatingSystem.IsWindows()) return;
        Install();
        _aliasAfterInstall = File.ReadAllText(_alias);
        _aclAfterInstall = unix_acl_tools.Entries(_path);
        AiCorpusSynchronizer.Uninstall(_project);
    }

    [unix_acl_tools.Fact] void should_rewrite_the_same_inode_in_place() => _aliasAfterInstall.ShouldContain("screenplay");
    [unix_acl_tools.Fact] void should_not_widen_or_drop_the_access_entries_on_install() => _aclAfterInstall.ShouldEqual(_acl);
    [unix_acl_tools.Fact] void should_not_widen_or_drop_the_access_entries_on_uninstall() => unix_acl_tools.Entries(_path).ShouldEqual(_acl);
    [unix_acl_tools.Fact] void should_keep_the_mode() => File.GetUnixFileMode(_path).ShouldEqual(_mode);
    [unix_acl_tools.Fact] void should_leave_no_backup_behind() => Directory.GetFiles(_project, "*.bak").ShouldBeEmpty();
}
