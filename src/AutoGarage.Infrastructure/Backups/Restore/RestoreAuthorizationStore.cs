using AutoGarage.Application.Features.Backups;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Extensions.Configuration;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed partial class RestoreAuthorizationStore
{
    private const int AuthorizationVersion = 2;

    private const int MaximumAuthorizationBytes = 16 * 1024;

    private static readonly TimeSpan AuthorizationLifetime =
        TimeSpan.FromMinutes(5);

    private static readonly byte[] AdditionalEntropy =
        Encoding.UTF8.GetBytes(
            "AutoGarage.Restore.Authorization.v1");

    private readonly SqlBackupConnectionFactory _connectionFactory;

    private readonly IConfiguration _configuration;

    private readonly string _directory;

    public RestoreAuthorizationStore(
        SqlBackupConnectionFactory connectionFactory,
        IConfiguration configuration)
    {
        _connectionFactory = connectionFactory
            ?? throw new ArgumentNullException(
                nameof(connectionFactory));

        _configuration = configuration
            ?? throw new ArgumentNullException(
                nameof(configuration));

        var localData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localData) ||
            !Path.IsPathFullyQualified(localData))
        {
            throw new InvalidOperationException(
                "Local application data is unavailable.");
        }

        _directory = Path.GetFullPath(
            Path.Combine(
                localData,
                "AutoGarage",
                "RestoreAuthorizations"));
    }

    public async Task<RestoreAuthorizationResponse> IssueAsync(
        long administratorId,
        Guid backupHistoryId,
        string backupSha256,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Restore authorization requires Windows.");
        }

        ValidateIdentity(
            administratorId,
            backupHistoryId,
            backupSha256);

        var verifiedServerName =
            await _connectionFactory.GetVerifiedServerIdentityAsync(
                cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        EnsureDirectory();

        var now = DateTimeOffset.UtcNow;

        var record = new RestoreAuthorizationRecord
        {
            Version = AuthorizationVersion,
            AuthorizationId = Guid.NewGuid(),
            BackupHistoryId = backupHistoryId,
            AdministratorId = administratorId,
            TargetDatabase = _connectionFactory.DatabaseName,
            MachineName = Environment.MachineName,
            SqlServerName = verifiedServerName,
            BackupSha256 = backupSha256.ToUpperInvariant(),
            IssuedAtUtc = now,
            ExpiresAtUtc = now.Add(AuthorizationLifetime)
        };

        var plaintext =
            JsonSerializer.SerializeToUtf8Bytes(record);

        try
        {
            var protectedData = ProtectedData.Protect(
                plaintext,
                AdditionalEntropy,
                DataProtectionScope.CurrentUser);

            if (protectedData.Length == 0 ||
                protectedData.Length > MaximumAuthorizationBytes)
            {
                throw new InvalidDataException(
                    "Invalid protected authorization size.");
            }

            var path = GetAuthorizationPath(
                record.AuthorizationId);

            using var stream = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);

            stream.Write(protectedData);

            stream.Flush(flushToDisk: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }

        return new RestoreAuthorizationResponse
        {
            AuthorizationId = record.AuthorizationId,
            BackupHistoryId = record.BackupHistoryId,
            TargetDatabase = record.TargetDatabase,
            ExpiresAtUtc = record.ExpiresAtUtc,
            Message =
                "Restore authorization issued successfully."
        };
    }

    public async Task ConsumeAsync(
        Guid authorizationId,
        Guid expectedBackupId,
        string expectedBackupSha256,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Restore authorization requires Windows.");
        }

        if (authorizationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Authorization ID is required.",
                nameof(authorizationId));
        }

        if (expectedBackupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID is required.",
                nameof(expectedBackupId));
        }

        ValidateChecksum(expectedBackupSha256);

        var verifiedServerName =
            await _connectionFactory.GetVerifiedServerIdentityAsync(
                cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        EnsureDirectory();

        var authorizationPath =
            GetAuthorizationPath(authorizationId);

        var consumedPath =
            GetConsumedPath(authorizationId);

        if (!File.Exists(authorizationPath))
        {
            throw new InvalidOperationException(
                "Restore authorization does not exist.");
        }

        RejectReparsePoint(authorizationPath);

        RestoreAuthorizationPermissionGuard
            .ValidateFile(authorizationPath);

        if (File.Exists(consumedPath))
        {
            throw new InvalidOperationException(
                "Restore authorization was already consumed.");
        }

        using var stream = new FileStream(
            authorizationPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);

        if (stream.Length <= 0 ||
            stream.Length > MaximumAuthorizationBytes)
        {
            throw new InvalidDataException(
                "Invalid restore authorization file size.");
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
                    "Restore authorization is invalid.");

            ValidateAuthorization(
                record,
                authorizationId,
                expectedBackupId,
                expectedBackupSha256);

            if (string.IsNullOrWhiteSpace(record.SqlServerName) ||
                !string.Equals(
                    record.SqlServerName,
                    verifiedServerName,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Restore authorization SQL Server " +
                    "instance mismatch.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            using var marker = new FileStream(
                consumedPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);

            var consumedAt = Encoding.UTF8.GetBytes(
                DateTimeOffset.UtcNow.ToString(
                    "O",
                    CultureInfo.InvariantCulture));

            marker.Write(consumedAt);

            marker.Flush(flushToDisk: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private void ValidateAuthorization(
        RestoreAuthorizationRecord record,
        Guid authorizationId,
        Guid expectedBackupId,
        string expectedBackupSha256)
    {
        ValidateIdentity(
            record.AdministratorId,
            record.BackupHistoryId,
            record.BackupSha256);

        if (record.Version != AuthorizationVersion ||
            record.AuthorizationId != authorizationId ||
            record.BackupHistoryId != expectedBackupId)
        {
            throw new InvalidOperationException(
                "Restore authorization identity mismatch.");
        }

        if (!string.Equals(
                record.TargetDatabase,
                _connectionFactory.DatabaseName,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Restore authorization database mismatch.");
        }

        if (!string.Equals(
                record.MachineName,
                Environment.MachineName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Restore authorization machine mismatch.");
        }

        if (!string.Equals(
                record.BackupSha256,
                expectedBackupSha256,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Authorized backup checksum mismatch.");
        }

        var now = DateTimeOffset.UtcNow;

        if (record.IssuedAtUtc > now ||
            record.ExpiresAtUtc <= now ||
            record.ExpiresAtUtc <= record.IssuedAtUtc ||
            record.ExpiresAtUtc - record.IssuedAtUtc
                != AuthorizationLifetime)
        {
            throw new InvalidOperationException(
                "Restore authorization expired or has " +
                "invalid timestamps.");
        }
    }

    private void ValidateIdentity(
        long administratorId,
        Guid backupHistoryId,
        string backupSha256)
    {
        var configuredId =
            _configuration["RestoreAuthorization:AdminUserId"];

        if (!long.TryParse(
                configuredId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var expectedAdminId) ||
            expectedAdminId <= 0 ||
            administratorId != expectedAdminId)
        {
            throw new InvalidOperationException(
                "Restore administrator identity mismatch.");
        }

        if (backupHistoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid backup ID is required.",
                nameof(backupHistoryId));
        }

        ValidateChecksum(backupSha256);
    }

    private static void ValidateChecksum(string checksum)
    {
        if (string.IsNullOrWhiteSpace(checksum) ||
            checksum.Length != 64 ||
            !checksum.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException(
                "Invalid backup SHA-256 checksum.");
        }
    }

    private string GetAuthorizationPath(Guid authorizationId)
    {
        return Path.Combine(
            _directory,
            $"{authorizationId:N}.authorization");
    }

    private string GetConsumedPath(Guid authorizationId)
    {
        return Path.Combine(
            _directory,
            $"{authorizationId:N}.consumed");
    }

    private void EnsureDirectory()
    {
        DirectoryInfo? current =
            new DirectoryInfo(_directory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Authorization storage cannot use " +
                    "symbolic links or reparse points.");
            }

            current = current.Parent;
        }

        var parent = Directory.GetParent(_directory)
            ?? throw new InvalidOperationException(
                "Authorization storage parent is invalid.");

        Directory.CreateDirectory(parent.FullName);

        RestoreAuthorizationPermissionGuard
            .ValidateDirectory(parent.FullName);

        Directory.CreateDirectory(_directory);

        RejectReparsePoint(_directory);

        RestoreAuthorizationPermissionGuard
            .ValidateDirectory(_directory);
    }

    private static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) &
             FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Unsafe authorization storage path.");
        }
    }
}