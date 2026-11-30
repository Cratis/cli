// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Cratis.Cli.for_PrivateConfigurationReplacement.on_windows;

public class when_the_existing_policy_cannot_be_replaced : given.a_broad_inheritable_dacl
{
    public enum Policy
    {
        ProtectedUser,
        ExplicitEveryone,
        ForeignOwner
    }

    [SupportedOSPlatform("windows")]
    static void SetForeignOwner(FileInfo file)
    {
        var owner = new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null);
        var command = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "icacls.exe"))
        {
            ArgumentList = { file.FullName, "/setowner", $"*{owner.Value}" }
        };
        using var process = Process.Start(command)!;
        process.WaitForExit(10_000).ShouldBeTrue();
        process.ExitCode.ShouldEqual(0);
        var access = file.GetAccessControl();
        access.GetOwner(typeof(SecurityIdentifier)).ShouldEqual(owner);
        access.AreAccessRulesProtected.ShouldBeFalse();
    }

    [Theory(Skip = "Requires Windows file access control.", SkipUnless = nameof(IsWindows), SkipType = typeof(given.a_broad_inheritable_dacl))]
    [InlineData(Policy.ProtectedUser)]
    [InlineData(Policy.ExplicitEveryone)]
    [InlineData(Policy.ForeignOwner)]
    [SupportedOSPlatform("windows")]
    void should_preserve_the_existing_configuration_and_its_access_policy(Policy policy)
    {
        if (policy == Policy.ForeignOwner) RequireElevatedAdministrator();
        CreateBroadFile(_path);
        var file = new FileInfo(_path);
        ApplyPolicy(file, policy);
        var originalAccess = file.GetAccessControl().GetSecurityDescriptorBinaryForm();

        var error = Catch.Exception(Save);

        (error is IOException).ShouldBeTrue();
        File.ReadAllText(_path).ShouldEqual(Original);
        file.GetAccessControl().GetSecurityDescriptorBinaryForm().SequenceEqual(originalAccess).ShouldBeTrue();
        ShouldLeaveOnlyTheConfiguration();
    }

    [SupportedOSPlatform("windows")]
    void ApplyPolicy(FileInfo file, Policy policy)
    {
        switch (policy)
        {
            case Policy.ProtectedUser:
                var restricted = new FileSecurity();
                restricted.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
                restricted.AddAccessRule(new FileSystemAccessRule(_user, FileSystemRights.Read | FileSystemRights.Delete, AccessControlType.Allow));
                file.SetAccessControl(restricted);
                break;
            case Policy.ExplicitEveryone:
                var access = file.GetAccessControl();
                var everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
                access.AddAccessRule(new FileSystemAccessRule(everyone, FileSystemRights.Read, AccessControlType.Allow));
                file.SetAccessControl(access);
                Rules(file.GetAccessControl()).Any(rule => !rule.IsInherited && rule.IdentityReference.Equals(everyone)).ShouldBeTrue();
                break;
            case Policy.ForeignOwner:
                SetForeignOwner(file);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(policy));
        }
    }
}
