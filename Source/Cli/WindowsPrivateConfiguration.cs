// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Claims;
using System.Security.Principal;

namespace Cratis.Cli;

/// <summary>Publishes a private configuration on a Windows filesystem that supports persistent DACLs.</summary>
[SupportedOSPlatform("windows")]
internal static partial class WindowsPrivateConfiguration
{
    const AccessControlSections Protection = AccessControlSections.Owner | AccessControlSections.Access;

    /// <summary>Stages a private file and replaces the destination only if its access policy permits it.</summary>
    /// <param name="path">The final configuration path.</param>
    /// <param name="json">The configuration contents.</param>
    /// <exception cref="IOException">The configuration cannot be published with verified private access.</exception>
    internal static void Write(string path, string json)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var user = identity.User ?? throw new IOException("Cannot establish the Windows identity for private CLI configuration.");
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        var backup = $"{temporary}.rollback";
        var staged = false;
        var backedUp = false;
        try
        {
            var replacing = CheckDestination(path, identity, user);
            const FileSystemRights StagingRights = FileSystemRights.Write | FileSystemRights.ReadPermissions | FileSystemRights.Synchronize;
            using (var stream = new FileInfo(temporary).Create(FileMode.CreateNew, StagingRights, FileShare.None, 4096, FileOptions.None, PrivateAccess(user)))
            {
                staged = true;
                VerifyPrivate(stream.GetAccessControl(), user);
                using var writer = new StreamWriter(stream);
                writer.Write(json);
            }

            if (replacing)
            {
                RetainOriginal(path, backup, identity, user);
                backedUp = true;
            }

            Rename(temporary, path, replacing);
            staged = false;
            try
            {
                VerifyPrivate(new FileInfo(path).GetAccessControl(Protection), user);
            }
            catch
            {
                // If restoring the original fails, leave the rollback link available for recovery.
                backedUp = false;
                if (replacing) Rename(backup, path, replace: true);
                else File.Delete(path);
                throw;
            }
        }
        catch (NotSupportedException error)
        {
            throw new IOException("Private Windows CLI configuration is not supported at this location.", error);
        }
        finally
        {
            if (staged) TryDelete(temporary);
            if (backedUp) TryDelete(backup);
        }
    }

    static FileSecurity PrivateAccess(SecurityIdentifier user)
    {
        var security = new FileSecurity();
        security.SetOwner(user);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl, AccessControlType.Allow));
        return security;
    }

    static bool CheckDestination(string path, WindowsIdentity identity, SecurityIdentifier user)
    {
        RawSecurityDescriptor descriptor;
        try
        {
            var file = new FileInfo(path);
            descriptor = ReadDescriptor(file.GetAccessControl(Protection));
            if (file.Attributes.HasFlag(FileAttributes.ReadOnly))
            {
                throw new IOException("Cannot replace a read-only CLI configuration.");
            }
        }
        catch (FileNotFoundException)
        {
            return false;
        }

        VerifyDestinationPolicy(descriptor, identity, user);
        return true;
    }

    static void RetainOriginal(string path, string backup, WindowsIdentity identity, SecurityIdentifier user)
    {
        // Check delete sharing before making a second link; a reader that blocks deletion
        // could otherwise prevent cleanup of the link as well as block replacement.
        const FileSystemRights Rights = FileSystemRights.Delete | FileSystemRights.ReadPermissions | FileSystemRights.Synchronize;
        using var original = new FileInfo(path).Create(FileMode.Open, Rights, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None, fileSecurity: null);
        VerifyDestinationPolicy(ReadDescriptor(original.GetAccessControl()), identity, user);

        // Keep the old file and its DACL available without making a second copy of its contents.
        if (!CreateHardLink(backup, path, 0)) throw NativeFailure("retain the original CLI configuration");
    }

    static void VerifyDestinationPolicy(RawSecurityDescriptor descriptor, WindowsIdentity identity, SecurityIdentifier user)
    {
        if (IsPrivate(descriptor, user)) return;
        if (IsOrdinaryInheritedAccess(descriptor, user) && HasLegacyOwner(descriptor, identity, user)) return;

        throw new IOException("Cannot replace the CLI configuration without changing its Windows access policy. Review the existing file's ownership and custom permissions, or delete it and log in again.");
    }

    static bool HasLegacyOwner(RawSecurityDescriptor descriptor, WindowsIdentity identity, SecurityIdentifier user) =>
        IsOwnedBy(descriptor, user) || IsOwnedByAdministratorsGroup(descriptor, identity);

    static bool IsOwnedByAdministratorsGroup(RawSecurityDescriptor descriptor, WindowsIdentity identity)
    {
        if (descriptor.Owner is not { } owner || !owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)) return false;

        // A UAC-filtered token lists Administrators as deny-only. That still establishes group
        // membership for migration; Windows still enforces the token's actual permissions.
        return identity.UserClaims.Any(claim => IsTokenGroupClaim(claim) && string.Equals(claim.Value, owner.Value, StringComparison.Ordinal));
    }

    static bool IsTokenGroupClaim(Claim claim)
    {
        // WindowsIdentity adds the subauthority to group SID claims, not to named token user attributes.
        if (!claim.Properties.ContainsKey(ClaimTypes.WindowsSubAuthority)) return false;
        return string.Equals(claim.Type, ClaimTypes.GroupSid, StringComparison.Ordinal) ||
               string.Equals(claim.Type, ClaimTypes.DenyOnlySid, StringComparison.Ordinal);
    }

    static bool IsOrdinaryInheritedAccess(RawSecurityDescriptor descriptor, SecurityIdentifier user)
    {
        // A replacement removes inherited entries, but must not override an explicit policy for another principal.
        if (IsProtected(descriptor) || descriptor.DiscretionaryAcl is not { } acl) return false;
        foreach (var entry in acl)
        {
            if (entry.IsInherited) continue;
            if (entry is not KnownAce rule || !user.Equals(rule.SecurityIdentifier)) return false;
        }
        return true;
    }

    static void VerifyPrivate(FileSecurity security, SecurityIdentifier user)
    {
        if (!IsPrivate(ReadDescriptor(security), user))
        {
            throw new IOException("Cannot verify current-user-only access to the Windows CLI configuration.");
        }
    }

    static RawSecurityDescriptor ReadDescriptor(FileSecurity security) => new(security.GetSecurityDescriptorBinaryForm(), 0);

    static bool IsPrivate(RawSecurityDescriptor descriptor, SecurityIdentifier user) => IsOwnedBy(descriptor, user) && IsPrivateDacl(descriptor, user);

    static bool IsPrivateDacl(RawSecurityDescriptor descriptor, SecurityIdentifier user) =>
        IsProtected(descriptor) && descriptor.DiscretionaryAcl is { Count: 1 } acl &&
        acl[0] is CommonAce { AceType: AceType.AccessAllowed, AceFlags: AceFlags.None } allow && GrantsFullControl(allow, user);

    static bool IsOwnedBy(RawSecurityDescriptor descriptor, SecurityIdentifier user) => descriptor.Owner is { } owner && owner.Equals(user);

    static bool IsProtected(RawSecurityDescriptor descriptor) => descriptor.ControlFlags.HasFlag(ControlFlags.DiscretionaryAclProtected);

    static bool GrantsFullControl(CommonAce allow, SecurityIdentifier user) =>
        !allow.AceFlags.HasFlag(AceFlags.InheritOnly) && user.Equals(allow.SecurityIdentifier) && allow.AccessMask == (int)FileSystemRights.FullControl;

    static void Rename(string source, string destination, bool replace)
    {
        const uint ReplaceExisting = 1;

        // A same-volume rename carries the staged DACL with the file. Never allow a copy fallback.
        if (!MoveFile(source, destination, replace ? ReplaceExisting : 0)) throw NativeFailure("rename the private CLI configuration");
    }

    static IOException NativeFailure(string operation) => new($"Cannot {operation} (Windows error {Marshal.GetLastPInvokeError()}).");

    static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Cleanup must not mask the original save failure.
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateHardLink(string newPath, string existingPath, nint securityAttributes);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "MoveFileExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MoveFile(string existingPath, string newPath, uint flags);
}
