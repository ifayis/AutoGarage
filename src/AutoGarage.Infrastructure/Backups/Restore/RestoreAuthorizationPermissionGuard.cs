using System.Security.AccessControl;
using System.Security.Principal;

namespace AutoGarage.Infrastructure.Backups.Restore;

internal static class RestoreAuthorizationPermissionGuard
{
    internal static void ValidateDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Restore authorization requires Windows.");
        }

        if (!Path.IsPathFullyQualified(path))
        {
            throw new InvalidOperationException(
                "Authorization directory must be absolute.");
        }

        var directory = new DirectoryInfo(path);

        if (!directory.Exists)
        {
            throw new DirectoryNotFoundException(
                "Authorization directory does not exist.");
        }

        if ((directory.Attributes &
             FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Authorization directory cannot use " +
                "symbolic links or reparse points.");
        }

        using var identity = WindowsIdentity.GetCurrent();

        var currentUser = identity.User
            ?? throw new UnauthorizedAccessException(
                "Current Windows identity is unavailable.");

        var security = directory.GetAccessControl(
            AccessControlSections.Owner |
            AccessControlSections.Access);

        ValidateSecurity(security, currentUser);
    }

    internal static void ValidateFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Restore authorization requires Windows.");
        }

        var file = new FileInfo(path);

        if (!file.Exists)
        {
            throw new FileNotFoundException(
                "Authorization file is missing.",
                path);
        }

        if ((file.Attributes &
             FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Authorization file cannot use reparse points.");
        }

        using var identity = WindowsIdentity.GetCurrent();

        var currentUser = identity.User
            ?? throw new UnauthorizedAccessException(
                "Current Windows identity is unavailable.");

        var security = file.GetAccessControl(
            AccessControlSections.Owner |
            AccessControlSections.Access);

        ValidateSecurity(security, currentUser);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void ValidateSecurity(
        FileSystemSecurity security,
        SecurityIdentifier currentUser)
    {
        var systemSid = new SecurityIdentifier(
            WellKnownSidType.LocalSystemSid,
            null);

        var administratorsSid = new SecurityIdentifier(
            WellKnownSidType.BuiltinAdministratorsSid,
            null);

        var owner = security.GetOwner(
            typeof(SecurityIdentifier))
            as SecurityIdentifier;

        if (owner is null ||
            (!owner.Equals(currentUser) &&
             !owner.Equals(systemSid) &&
             !owner.Equals(administratorsSid)))
        {
            throw new UnauthorizedAccessException(
                "Authorization storage has an unexpected owner.");
        }

        var descriptor = new RawSecurityDescriptor(
            security.GetSecurityDescriptorBinaryForm(),
            0);

        if (descriptor.DiscretionaryAcl is null)
        {
            throw new UnauthorizedAccessException(
                "Authorization storage has no protective ACL.");
        }

        var rules = security.GetAccessRules(
            includeExplicit: true,
            includeInherited: true,
            targetType: typeof(SecurityIdentifier));

        var currentUserHasAccess = false;

        foreach (FileSystemAccessRule rule in rules)
        {
            if (rule.AccessControlType !=
                AccessControlType.Allow)
            {
                continue;
            }

            if (rule.IdentityReference
                is not SecurityIdentifier sid)
            {
                throw new UnauthorizedAccessException(
                    "Unknown authorization storage identity.");
            }

            if (sid.Equals(currentUser))
            {
                if ((rule.PropagationFlags &
                     PropagationFlags.InheritOnly) == 0)
                {
                    currentUserHasAccess = true;
                }

                continue;
            }

            if (sid.Equals(systemSid) ||
                sid.Equals(administratorsSid))
            {
                continue;
            }

            throw new UnauthorizedAccessException(
                "Authorization storage grants access " +
                "to an unapproved Windows identity.");
        }

        if (!currentUserHasAccess)
        {
            throw new UnauthorizedAccessException(
                "Application identity has no explicit " +
                "or inherited authorization storage access.");
        }
    }
}