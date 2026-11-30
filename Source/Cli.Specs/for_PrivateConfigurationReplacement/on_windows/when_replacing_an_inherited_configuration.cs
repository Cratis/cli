// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.on_windows;

public class when_replacing_an_inherited_configuration : given.a_broad_inheritable_dacl
{
    [Theory(Skip = "Requires Windows file access control.", SkipUnless = nameof(IsWindows), SkipType = typeof(given.a_broad_inheritable_dacl))]
    [InlineData(false, FileSystemRights.FullControl)]
    [InlineData(false, FileSystemRights.Modify)]
    [InlineData(true, FileSystemRights.Modify)]
    [SupportedOSPlatform("windows")]
    void should_publish_the_replacement_and_remove_inherited_readers(bool administratorsOwnFile, FileSystemRights inheritedUserRights)
    {
        if (administratorsOwnFile) RequireElevatedAdministrator();

        // The fixture must be able to assign the owner, but need not grant full control of the old file.
        SetDirectoryAccess(inheritedUserRights | FileSystemRights.TakeOwnership);
        var owner = administratorsOwnFile ? new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) : _user;
        CreateBroadFile(_path, owner);
        if (inheritedUserRights == FileSystemRights.Modify)
        {
            var access = new FileInfo(_path).GetAccessControl(AccessControlSections.Access);
            Rules(access).Any(rule => rule.IdentityReference.Equals(_user) && rule.FileSystemRights.HasFlag(FileSystemRights.FullControl)).ShouldBeFalse();
        }

        Save();

        ReadContext().ShouldEqual(Replacement);
        ShouldHaveOnlyCurrentUserAccess();
        ShouldLeaveOnlyTheConfiguration();
    }
}
