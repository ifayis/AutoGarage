using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed partial class RestoreAuthorizationStore
{
    private const uint GenericReadAccess = 0x80000000;

    private const uint DeleteAccess = 0x00010000;

    private const uint OpenExisting = 3;

    private const uint OpenReparsePoint = 0x00200000;

    private const int FileDispositionInfoClass = 4;

    private readonly object _cleanupSync = new();

    public (int Deleted, int Skipped)
        CleanupExpiredAuthorizations()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Authorization cleanup requires Windows.");
        }

        lock (_cleanupSync)
        {
            EnsureDirectory();

            var deleted = 0;
            var skipped = 0;

            var now = DateTimeOffset.UtcNow;

            foreach (var path in Directory.EnumerateFiles(
                         _directory,
                         "*.authorization",
                         SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var fileName =
                        Path.GetFileNameWithoutExtension(path);

                    if (!Guid.TryParseExact(
                            fileName,
                            "N",
                            out var authorizationId) ||
                        authorizationId == Guid.Empty)
                    {
                        skipped++;
                        continue;
                    }

                    var expectedPath =
                        GetAuthorizationPath(authorizationId);

                    if (!string.Equals(
                            Path.GetFullPath(path),
                            expectedPath,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        skipped++;
                        continue;
                    }

                    if (DeleteExpiredAuthorization(
                            expectedPath,
                            authorizationId,
                            now))
                    {
                        deleted++;
                    }
                }
                catch (Exception ex) when (
                    ex is IOException or
                          UnauthorizedAccessException or
                          CryptographicException or
                          JsonException or
                          InvalidDataException or
                          Win32Exception)
                {
                    skipped++;
                }
            }

            return (deleted, skipped);
        }
    }

    private bool DeleteExpiredAuthorization(
        string path,
        Guid expectedAuthorizationId,
        DateTimeOffset now)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Authorization cleanup requires Windows.");
        }

        RejectReparsePoint(path);

        RestoreAuthorizationPermissionGuard
            .ValidateFile(path);

        using var handle = CreateFileW(
            path,
            GenericReadAccess | DeleteAccess,
            0,
            IntPtr.Zero,
            OpenExisting,
            OpenReparsePoint,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error());
        }

        var attributes = File.GetAttributes(handle);

        if ((attributes & FileAttributes.ReparsePoint) != 0 ||
            (attributes & FileAttributes.Directory) != 0)
        {
            throw new IOException(
                "Unsafe authorization cleanup file.");
        }

        using var stream = new FileStream(
            handle,
            FileAccess.Read);

        if (stream.Length <= 0 ||
            stream.Length > MaximumAuthorizationBytes)
        {
            throw new InvalidDataException(
                "Unexpected authorization file size.");
        }

        var protectedData = new byte[(int)stream.Length];

        stream.ReadExactly(protectedData);

        var plaintext = ProtectedData.Unprotect(
            protectedData,
            AdditionalEntropy,
            DataProtectionScope.CurrentUser);

        try
        {
            var record =
                JsonSerializer.Deserialize<
                    RestoreAuthorizationRecord>(plaintext)
                ?? throw new InvalidDataException(
                    "Authorization record is invalid.");

            if ((record.Version != 1 &&
                record.Version != AuthorizationVersion) ||
                record.AuthorizationId != expectedAuthorizationId ||
                record.BackupHistoryId == Guid.Empty ||
                record.AdministratorId <= 0 ||
                string.IsNullOrWhiteSpace(
                    record.TargetDatabase) ||
                !string.Equals(
                    record.MachineName,
                    Environment.MachineName,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Authorization identity is invalid.");
            }

            ValidateChecksum(record.BackupSha256);

            if (record.IssuedAtUtc == default ||
                record.ExpiresAtUtc == default ||
                record.IssuedAtUtc > now ||
                record.ExpiresAtUtc <= record.IssuedAtUtc ||
                record.ExpiresAtUtc - record.IssuedAtUtc
                    != AuthorizationLifetime)
            {
                throw new InvalidDataException(
                    "Authorization timestamps are invalid.");
            }

            // Preserve authorizations that are still valid.
            if (record.ExpiresAtUtc > now)
            {
                return false;
            }

            var disposition = new AuthorizationFileDisposition
            {
                DeleteFile = 1
            };

            if (!SetFileInformationByHandle(
                    handle,
                    FileDispositionInfoClass,
                    ref disposition,
                    (uint)Marshal.SizeOf<
                        AuthorizationFileDisposition>()))
            {
                throw new Win32Exception(
                    Marshal.GetLastWin32Error());
            }

            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AuthorizationFileDisposition
    {
        public byte DeleteFile;
    }

    [DllImport(
        "kernel32.dll",
        CharSet = CharSet.Unicode,
        ExactSpelling = true,
        SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport(
        "kernel32.dll",
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(
        SafeFileHandle fileHandle,
        int fileInformationClass,
        ref AuthorizationFileDisposition fileInformation,
        uint bufferSize);
}