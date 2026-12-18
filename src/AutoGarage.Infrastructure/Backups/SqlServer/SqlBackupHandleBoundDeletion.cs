using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

/// <summary>
/// Low-level, Windows-only, identity-bound deletion.
/// The caller MUST hold the cross-process backup mutex, verify the
/// encrypted package, and independently confirm SQL termination.
/// </summary>
internal sealed class SqlBackupHandleBoundDeletion
{
    private const uint DeleteAccess = 0x00010000;
    private const uint FileReadAttributes = 0x00000080;
    private const uint OpenExisting = 3;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const int FileDispositionInfo = 4;

    private readonly SqlBackupSecureFileInspector _inspector;
    private readonly SqlBackupWindowsFileIdentityReader _identityReader = new();

    internal SqlBackupHandleBoundDeletion(string stagingDirectory)
    {
        _inspector = new SqlBackupSecureFileInspector(stagingDirectory);
    }

    internal void DeleteVerified(
        string backupPath,
        SqlBackupWindowsFileIdentity expectedIdentity)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Handle-bound SQL staging cleanup requires Windows.");

        _inspector.RequireSameIdentity(backupPath, expectedIdentity);
      
        using var handle = CreateFileW(
            Path.GetFullPath(backupPath),
            DeleteAccess | FileReadAttributes,
            0,
            IntPtr.Zero,
            OpenExisting,
            FileFlagOpenReparsePoint,
            IntPtr.Zero);

        if (handle.IsInvalid)
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "Cannot open staging file exclusively for cleanup.");

        var openedIdentity = _identityReader.Read(handle);

        if (openedIdentity.VolumeSerialNumber !=
                expectedIdentity.VolumeSerialNumber ||
            openedIdentity.FileIndex != expectedIdentity.FileIndex)
        {
            throw new InvalidOperationException(
                "Staging file identity changed before deletion.");
        }

        var disposition = new FileDispositionInformation
        {
            DeleteFile = 1
        };

        if (!SetFileInformationByHandle(
                handle,
                FileDispositionInfo,
                ref disposition,
                (uint)Marshal.SizeOf<FileDispositionInformation>()))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "Windows refused handle-bound staging deletion.");
        }

    }


    [StructLayout(LayoutKind.Sequential)]
    private struct FileDispositionInformation
    {
        public byte DeleteFile;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW",
        CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(
        SafeFileHandle handle,
        int fileInformationClass,
        ref FileDispositionInformation information,
        uint bufferSize);
}
