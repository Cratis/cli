// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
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
            var replacing = CheckDestination(path, user);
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
                RetainOriginal(path, backup, user);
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

    static bool CheckDestination(string path, SecurityIdentifier user)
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

        VerifyDestinationPolicy(descriptor, user);
        return true;
    }

    static void RetainOriginal(string path, string backup, SecurityIdentifier user)
    {
        // Check delete sharing before making a second link; a reader that blocks deletion
        // could otherwise prevent cleanup of the link as well as block replacement.
        const FileSystemRights Rights = FileSystemRights.Delete | FileSystemRights.ReadPermissions | FileSystemRights.Synchronize;
        using var original = new FileInfo(path).Create(FileMode.Open, Rights, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None, fileSecurity: null);
        VerifyDestinationPolicy(ReadDescriptor(original.GetAccessControl()), user);

        // Keep the old file and its DACL available without making a second copy of its contents.
        if (!CreateHardLink(backup, path, 0)) throw NativeFailure("retain the original CLI configuration");
    }

    static void VerifyDestinationPolicy(RawSecurityDescriptor descriptor, SecurityIdentifier user)
    {
        if (!IsOwnedBy(descriptor, user) || (!IsPrivateDacl(descriptor, user) && !IsOrdinaryInheritedAccess(descriptor, user)))
        {
            throw new IOException("Cannot replace the CLI configuration without changing its Windows access policy.");
        }
    }

    static bool IsOrdinaryInheritedAccess(RawSecurityDescriptor descriptor, SecurityIdentifier user)
    {
        // Legacy files may inherit broad grants. Tighten those, but do not discard explicit policy
        // or grant the current user more rights than the old file did.
        if (IsProtected(descriptor) || descriptor.DiscretionaryAcl is not { } acl) return false;
        var userHasFullControl = false;
        foreach (var entry in acl)
        {
            if (entry is not CommonAce { AceType: AceType.AccessAllowed } allow) return false;
            if (!IsInheritedOrForUser(allow, user)) return false;
            userHasFullControl |= GrantsFullControl(allow, user);
        }
        return userHasFullControl;
    }

    static void VerifyPrivate(FileSecurity security, SecurityIdentifier user)
    {
        var descriptor = ReadDescriptor(security);
        if (!IsOwnedBy(descriptor, user) || !IsPrivateDacl(descriptor, user))
        {
            throw new IOException("Cannot verify current-user-only access to the Windows CLI configuration.");
        }
    }

    static RawSecurityDescriptor ReadDescriptor(FileSecurity security) => new(security.GetSecurityDescriptorBinaryForm(), 0);

    static bool IsPrivateDacl(RawSecurityDescriptor descriptor, SecurityIdentifier user) =>
        IsProtected(descriptor) && descriptor.DiscretionaryAcl is { Count: 1 } acl &&
        acl[0] is CommonAce { AceType: AceType.AccessAllowed, AceFlags: AceFlags.None } allow && GrantsFullControl(allow, user);

    static bool IsInheritedOrForUser(CommonAce allow, SecurityIdentifier user) => allow.IsInherited || user.Equals(allow.SecurityIdentifier);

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
