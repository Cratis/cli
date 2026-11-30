// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.AccessControl;
using Cratis.Cli.for_DesktopMcp.given;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.on_windows;

public class when_the_existing_policy_is_more_restrictive : given.a_broad_inheritable_dacl
{
    byte[] _originalAccess = [];
    Exception? _error;

    void Establish()
    {
        if (!OperatingSystem.IsWindows()) return;
        var access = new FileSecurity();
        access.SetOwner(_user);
        access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        access.AddAccessRule(new FileSystemAccessRule(_user, FileSystemRights.Read | FileSystemRights.Delete, AccessControlType.Allow));
        CreateBroadFile(_path);
        var file = new FileInfo(_path);
        file.SetAccessControl(access);
        _originalAccess = file.GetAccessControl().GetSecurityDescriptorBinaryForm();
    }

    void Because()
    {
        if (OperatingSystem.IsWindows()) _error = Catch.Exception(Save);
    }

    [windows_only.Fact]
    void should_not_broaden_access_or_replace_the_configuration()
    {
        (_error is IOException).ShouldBeTrue();
        File.ReadAllText(_path).ShouldEqual(Original);
#pragma warning disable CA1416 // The Windows-only fact excludes other platforms during discovery.
        new FileInfo(_path).GetAccessControl().GetSecurityDescriptorBinaryForm().SequenceEqual(_originalAccess).ShouldBeTrue();
#pragma warning restore CA1416
        ShouldLeaveOnlyTheConfiguration();
    }
}
