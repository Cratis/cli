// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.given;

public class a_broad_inheritable_dacl : a_config_path
{
    protected SecurityIdentifier _user = null!;
    SecurityIdentifier _everyone = null!;

    public static bool IsWindows => OperatingSystem.IsWindows();

    [SupportedOSPlatform("windows")]
    protected static void RequireElevatedAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        Assert.SkipUnless(new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator), "Assigning this fixture's owner requires an elevated Windows administrator.");
    }

    [SupportedOSPlatform("windows")]
    protected static IEnumerable<FileSystemAccessRule> Rules(FileSecurity security) => security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();

    void Establish()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var identity = WindowsIdentity.GetCurrent();
        _user = identity.User!;
        _everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
        SetDirectoryAccess(FileSystemRights.FullControl);
    }

    [SupportedOSPlatform("windows")]
    protected void SetDirectoryAccess(FileSystemRights inheritedUserRights)
    {
        var access = new DirectorySecurity();
        access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        access.AddAccessRule(new FileSystemAccessRule(_user, FileSystemRights.FullControl, AccessControlType.Allow));
        const InheritanceFlags Inheritance = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        access.AddAccessRule(new FileSystemAccessRule(_user, inheritedUserRights, Inheritance, PropagationFlags.InheritOnly, AccessControlType.Allow));
        access.AddAccessRule(new FileSystemAccessRule(_everyone, FileSystemRights.Read, Inheritance, PropagationFlags.InheritOnly, AccessControlType.Allow));
        var anonymous = new SecurityIdentifier(WellKnownSidType.AnonymousSid, null);
        access.AddAccessRule(new FileSystemAccessRule(anonymous, FileSystemRights.Read, Inheritance, PropagationFlags.InheritOnly, AccessControlType.Deny));
        new DirectoryInfo(_directory).SetAccessControl(access);
    }

    [SupportedOSPlatform("windows")]
    protected void CreateBroadFile(string path, SecurityIdentifier? owner = null)
    {
        File.WriteAllText(path, Original);
        var file = new FileInfo(path);
        var access = file.GetAccessControl();
        access.SetOwner(owner ?? _user);
        file.SetAccessControl(access);
        access = file.GetAccessControl();
        access.GetOwner(typeof(SecurityIdentifier)).ShouldEqual(owner ?? _user);
        access.AreAccessRulesProtected.ShouldBeFalse();
        Rules(access).Any(rule => rule.IsInherited && rule.IdentityReference.Equals(_everyone) && rule.FileSystemRights.HasFlag(FileSystemRights.ReadData)).ShouldBeTrue();
    }

    [SupportedOSPlatform("windows")]
    protected void ShouldHaveOnlyCurrentUserAccess()
    {
        var access = new FileInfo(_path).GetAccessControl();
        access.AreAccessRulesProtected.ShouldBeTrue();
        access.GetOwner(typeof(SecurityIdentifier)).ShouldEqual(_user);
        var rule = Rules(access).Single();
        rule.IdentityReference.ShouldEqual(_user);
        rule.AccessControlType.ShouldEqual(AccessControlType.Allow);
        rule.IsInherited.ShouldBeFalse();
        rule.FileSystemRights.HasFlag(FileSystemRights.ReadData).ShouldBeTrue();
    }
}
