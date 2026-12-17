
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed record SqlBackupWindowsFileIdentity(
    uint VolumeSerialNumber,
    ulong FileIndex,
    long SizeBytes);

internal sealed class SqlBackupWindowsFileIdentityReader
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;

        public FileTime CreationTime;
        public FileTime LastAccessTime;
        public FileTime LastWriteTime;

        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport(
        "kernel32.dll",
        SetLastError = true,
        ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle handle,
        out ByHandleFileInformation information);

    public SqlBackupWindowsFileIdentity Read(
        SafeFileHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Windows file identity verification " +
                "requires Windows.");
        }

        if (handle.IsInvalid || handle.IsClosed)
        {
            throw new InvalidOperationException(
                "File handle is invalid or closed.");
        }

        if (!GetFileInformationByHandle(
                handle,
                out var information))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "Unable to read Windows file identity.");
        }

        var attributes =
            (FileAttributes)information.FileAttributes;

        if ((attributes & FileAttributes.Directory) != 0)
        {
            throw new InvalidDataException(
                "A directory cannot be treated as a backup file.");
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                "Reparse-point backup files are prohibited.");
        }

        // Hard links make pathname-based ownership ambiguous.
        if (information.NumberOfLinks != 1)
        {
            throw new InvalidDataException(
                "Backup file must have exactly one hard link.");
        }

        var fileIndex =
            ((ulong)information.FileIndexHigh << 32) |
            information.FileIndexLow;

        var size =
            ((ulong)information.FileSizeHigh << 32) |
            information.FileSizeLow;

        if (fileIndex == 0 || size > long.MaxValue)
        {
            throw new InvalidDataException(
                "Invalid or unsupported file identity.");
        }

        return new SqlBackupWindowsFileIdentity(
            information.VolumeSerialNumber,
            fileIndex,
            (long)size);
    }
}
