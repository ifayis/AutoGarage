using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AutoGarage.Infrastructure.Backups.Restore;

internal static class RestoreCatalogSnapshotStore
{
    private const int MaximumSnapshotBytes = 256 * 1024;
    private const int MaximumPlaintextBytes = 128 * 1024;

    private static readonly byte[] AdditionalEntropy =
        Encoding.UTF8.GetBytes(
            "AutoGarage.Restore.CatalogSnapshot.v1");

    private static readonly JsonSerializerOptions JsonOptions =
        new()
        {
            PropertyNameCaseInsensitive = false,

            UnmappedMemberHandling =
                JsonUnmappedMemberHandling.Disallow,

            MaxDepth = 16
        };

    internal static void SaveVerified(
        RestoreCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Catalog snapshot protection requires Windows.");
        }

        if (snapshot.Selected is null ||
            snapshot.Recovery is null)
        {
            throw new InvalidDataException(
                "Catalog snapshot entries are missing.");
        }

        snapshot.Validate(
            snapshot.OperationId,
            snapshot.SqlServerName,
            snapshot.TargetDatabase,
            snapshot.Selected.BackupHistoryId,
            snapshot.Recovery.BackupHistoryId,
            snapshot.SelectedBackupSetGuid);

        var directory = GetDirectory();

        EnsureDirectory(directory);

        var finalPath = GetSnapshotPath(
            directory,
            snapshot.OperationId);

        var temporaryPath = Path.Combine(
            directory,
            $"{snapshot.OperationId:N}.{Guid.NewGuid():N}.tmp");

        byte[]? plaintext = null;
        byte[]? protectedBytes = null;

        try
        {
            plaintext = JsonSerializer.SerializeToUtf8Bytes(
                snapshot,
                JsonOptions);

            if (plaintext.Length is <= 0 or > MaximumPlaintextBytes)
            {
                throw new InvalidDataException(
                    "Catalog snapshot plaintext size is invalid.");
            }

            protectedBytes = ProtectedData.Protect(
                plaintext,
                AdditionalEntropy,
                DataProtectionScope.CurrentUser);

            if (protectedBytes.Length is <= 0 or > MaximumSnapshotBytes)
            {
                throw new InvalidDataException(
                    "Protected catalog snapshot size is invalid.");
            }

            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.WriteThrough))
            {
                RejectReparsePoint(
                    File.GetAttributes(stream.SafeFileHandle));

                stream.Write(
                    protectedBytes,
                    0,
                    protectedBytes.Length);

                stream.Flush(flushToDisk: true);
            }

            ValidateExistingDirectory(directory);

            RestoreAuthorizationPermissionGuard
                .ValidateFile(temporaryPath);

            RejectReparsePoint(
                File.GetAttributes(temporaryPath));

            File.Move(
                temporaryPath,
                finalPath,
                overwrite: false);

            var persisted = ReadVerified(
                snapshot.OperationId,
                snapshot.SqlServerName,
                snapshot.TargetDatabase,
                snapshot.Selected.BackupHistoryId,
                snapshot.Recovery.BackupHistoryId,
                snapshot.SelectedBackupSetGuid);

            if (persisted != snapshot)
            {
                throw new InvalidDataException(
                    "Stored catalog snapshot does not match " +
                    "the original snapshot.");
            }
        }
        finally
        {
            if (plaintext is not null)
            {
                CryptographicOperations.ZeroMemory(
                    plaintext);
            }

            if (protectedBytes is not null)
            {
                CryptographicOperations.ZeroMemory(
                    protectedBytes);
            }
        }
    }

    internal static RestoreCatalogSnapshot ReadVerified(
        Guid operationId,
        string expectedServerName,
        string expectedDatabase,
        Guid expectedSelectedId,
        Guid expectedRecoveryId,
        Guid expectedBackupSetGuid)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Catalog snapshot protection requires Windows.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedServerName);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedDatabase);

        if (operationId == Guid.Empty ||
            expectedSelectedId == Guid.Empty ||
            expectedRecoveryId == Guid.Empty ||
            expectedSelectedId == expectedRecoveryId ||
            expectedBackupSetGuid == Guid.Empty)
        {
            throw new InvalidDataException(
                "Invalid expected catalog snapshot identity.");
        }

        var directory = GetDirectory();

        ValidateExistingDirectory(directory);

        var path = GetSnapshotPath(
            directory,
            operationId);

        RejectReparsePoint(
            File.GetAttributes(path));

        RestoreAuthorizationPermissionGuard
            .ValidateFile(path);

        byte[]? protectedBytes = null;
        byte[]? plaintext = null;

        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                4096,
                FileOptions.SequentialScan);

            RejectReparsePoint(
                File.GetAttributes(stream.SafeFileHandle));

            if (stream.Length is <= 0 or > MaximumSnapshotBytes)
            {
                throw new InvalidDataException(
                    "Stored catalog snapshot size is invalid.");
            }

            protectedBytes = new byte[
                checked((int)stream.Length)];

            stream.ReadExactly(protectedBytes);

            if (stream.ReadByte() != -1)
            {
                throw new InvalidDataException(
                    "Unexpected catalog snapshot content.");
            }

            plaintext = ProtectedData.Unprotect(
                protectedBytes,
                AdditionalEntropy,
                DataProtectionScope.CurrentUser);

            if (plaintext.Length is <= 0 or > MaximumPlaintextBytes)
            {
                throw new InvalidDataException(
                    "Decrypted catalog snapshot size is invalid.");
            }

            var snapshot =
                JsonSerializer.Deserialize<RestoreCatalogSnapshot>(
                    plaintext,
                    JsonOptions)
                ?? throw new InvalidDataException(
                    "Catalog snapshot is empty.");

            snapshot.Validate(
                operationId,
                expectedServerName,
                expectedDatabase,
                expectedSelectedId,
                expectedRecoveryId,
                expectedBackupSetGuid);

            return snapshot;
        }
        finally
        {
            if (plaintext is not null)
            {
                CryptographicOperations.ZeroMemory(
                    plaintext);
            }

            if (protectedBytes is not null)
            {
                CryptographicOperations.ZeroMemory(
                    protectedBytes);
            }
        }
    }

    private static string GetDirectory()
    {
        var localData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localData) ||
            !Path.IsPathFullyQualified(localData))
        {
            throw new InvalidOperationException(
                "Local application data is unavailable.");
        }

        return Path.GetFullPath(
            Path.Combine(
                localData,
                "AutoGarage",
                "RestoreCatalogSnapshots"));
    }

    private static string GetSnapshotPath(
        string directory,
        Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Restore operation ID cannot be empty.",
                nameof(operationId));
        }

        return Path.Combine(
            directory,
            $"{operationId:N}.snapshot");
    }

    private static void EnsureDirectory(
        string directory)
    {
        var parent = Directory.GetParent(directory)
            ?? throw new InvalidOperationException(
                "Catalog snapshot parent is invalid.");

        ValidateDirectoryChain(parent.FullName);

        RestoreAuthorizationPermissionGuard
            .ValidateDirectory(parent.FullName);

        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        ValidateExistingDirectory(directory);
    }

    private static void ValidateExistingDirectory(
        string directory)
    {
        ValidateDirectoryChain(directory);

        var parent = Directory.GetParent(directory)
            ?? throw new InvalidOperationException(
                "Catalog snapshot parent is invalid.");

        RestoreAuthorizationPermissionGuard
            .ValidateDirectory(parent.FullName);

        RestoreAuthorizationPermissionGuard
            .ValidateDirectory(directory);
    }

    private static void ValidateDirectoryChain(
        string directory)
    {
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new InvalidDataException(
                "Snapshot directory must be absolute.");
        }

        DirectoryInfo? current =
            new DirectoryInfo(directory);

        while (current is not null)
        {
            if (!current.Exists)
            {
                throw new DirectoryNotFoundException(
                    "Required snapshot directory is missing.");
            }

            RejectReparsePoint(current.Attributes);

            current = current.Parent;
        }
    }

    private static void RejectReparsePoint(
        FileAttributes attributes)
    {
        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                "Catalog snapshot storage cannot use " +
                "symbolic links or reparse points.");
        }
    }
}