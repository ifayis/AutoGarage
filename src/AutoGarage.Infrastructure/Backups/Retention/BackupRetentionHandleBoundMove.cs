
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Win32.SafeHandles;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed class BackupRetentionHandleBoundMove
{
    private const uint DeleteAccess = 0x00010000;
    private const uint FileReadAttributes = 0x00000080;
    private const uint OpenExisting = 3;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const int FileRenameInfoClass = 3;

    private readonly BackupRetentionQuarantinePaths _paths;
    private readonly SqlBackupWindowsFileIdentityReader
        _identityReader = new();

    public BackupRetentionHandleBoundMove(
        BackupRetentionQuarantinePaths paths)
    {
        _paths = paths
            ?? throw new ArgumentNullException(nameof(paths));
    }

    // Only called after the catalog transaction commits. Never unlink by path.
    internal void PurgeCommitted(Guid id, SqlBackupWindowsFileIdentity expected, string sha256)
    {
        var path = _paths.GetQuarantinePath(id);
        using var handle = CreateFileW(path, DeleteAccess | 0x80000000u, 0,
            IntPtr.Zero, OpenExisting, FileFlagOpenReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        if (_identityReader.Read(handle) != expected)
            throw new IOException("Quarantine identity changed.");
        using var file = new FileStream(handle, FileAccess.Read);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file));
        if (!hash.Equals(sha256, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Quarantine checksum changed.");
        var flag = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteInt32(flag, 1);
            // FileDispositionInfo
            if (!SetFileInformationByHandle(handle, 4, flag, 4))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { Marshal.FreeHGlobal(flag); }
    }

    internal void MoveVerified(
        Guid backupId,
        SqlBackupWindowsFileIdentity expectedIdentity)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Retention quarantine requires Windows.");
        }

        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        var sourcePath = _paths.GetPackagePath(backupId);
        var destinationPath = _paths.GetQuarantinePath(backupId);

        if (!string.Equals(
            Path.GetPathRoot(sourcePath),
            Path.GetPathRoot(destinationPath),
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Source and quarantine must use the same volume.");
        }

        if (Path.Exists(destinationPath))
        {
            throw new IOException(
                "Retention quarantine destination already exists.");
        }

        using (var handle = CreateFileW(
            sourcePath,
            DeleteAccess | FileReadAttributes,
            0,
            IntPtr.Zero,
            OpenExisting,
            FileFlagOpenReparsePoint,
            IntPtr.Zero))
        {
            if (handle.IsInvalid)
            {
                throw new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Cannot open the retention package exclusively.");
            }

            var openedIdentity = _identityReader.Read(handle);

            if (openedIdentity != expectedIdentity)
            {
                throw new InvalidOperationException(
                    "Backup package identity changed before quarantine.");
            }

            RenameByHandle(handle, destinationPath);
        }

        if (Path.Exists(sourcePath))
        {
            throw new IOException(
                "Source package still exists after quarantine rename.");
        }

        using var destination = new FileStream(
            destinationPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);

        var finalIdentity =
            _identityReader.Read(destination.SafeFileHandle);

        if (finalIdentity != expectedIdentity)
        {
            throw new InvalidDataException(
                "Quarantined package identity does not match.");
        }
    }


    private static void RenameByHandle(
        SafeFileHandle handle,
        string destinationPath)
    {
        var filenameBytes = Encoding.Unicode.GetBytes(
            destinationPath);

        var header = new FileRenameInformationHeader
        {
            ReplaceIfExists = 0,
            RootDirectory = IntPtr.Zero,
            FileNameLength =
                checked((uint)filenameBytes.Length)
        };

        var filenameOffset = checked((int)
            Marshal.OffsetOf<FileRenameInformationHeader>(
                nameof(FileRenameInformationHeader.FileName)));

        var bufferSize = checked(
            filenameOffset + filenameBytes.Length + 2);

        var buffer = Marshal.AllocHGlobal(bufferSize);

        try
        {
            for (var i = 0; i < bufferSize; i++)
            {
                Marshal.WriteByte(buffer, i, 0);
            }

            Marshal.StructureToPtr(
                header,
                buffer,
                false);

            Marshal.Copy(
                filenameBytes,
                0,
                IntPtr.Add(buffer, filenameOffset),
                filenameBytes.Length);

            if (!SetFileInformationByHandle(
                handle,
                FileRenameInfoClass,
                buffer,
                checked((uint)bufferSize)))
            {
                throw new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Windows refused the handle-bound quarantine rename.");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    internal void MoveBackVerified(
        Guid backupId,
        SqlBackupWindowsFileIdentity expectedIdentity)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Retention rollback requires Windows.");
        }

        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        var sourcePath = _paths.GetQuarantinePath(backupId);
        var destinationPath = _paths.GetPackagePath(backupId);

        if (!string.Equals(
            Path.GetPathRoot(sourcePath),
            Path.GetPathRoot(destinationPath),
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Rollback requires the same filesystem volume.");
        }

        if (Path.Exists(destinationPath))
        {
            throw new IOException(
                "Cannot roll back because the original package path exists.");
        }

        using (var handle = CreateFileW(
            sourcePath,
            DeleteAccess | FileReadAttributes,
            0,
            IntPtr.Zero,
            OpenExisting,
            FileFlagOpenReparsePoint,
            IntPtr.Zero))
        {
            if (handle.IsInvalid)
            {
                throw new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Cannot open quarantined package exclusively.");
            }

            var actualIdentity = _identityReader.Read(handle);

            if (actualIdentity != expectedIdentity)
            {
                throw new InvalidOperationException(
                    "Quarantined package identity changed before rollback.");
            }

            RenameByHandle(handle, destinationPath);
        }

        if (Path.Exists(sourcePath))
        {
            throw new IOException(
                "Quarantined source still exists after rollback.");
        }

        using var restored = new FileStream(
            destinationPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);

        var restoredIdentity =
            _identityReader.Read(restored.SafeFileHandle);

        if (restoredIdentity != expectedIdentity)
        {
            throw new InvalidDataException(
                "Restored package identity does not match.");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileRenameInformationHeader
    {
        public uint ReplaceIfExists;
        public IntPtr RootDirectory;
        public uint FileNameLength;
        public ushort FileName;
    }

    [DllImport(
        "kernel32.dll",
        EntryPoint = "CreateFileW",
        CharSet = CharSet.Unicode,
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
        SafeFileHandle handle,
        int fileInformationClass,
        IntPtr information,
        uint bufferSize);
}
