
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal enum SqlStagingEntryKind
{
    CandidateBackup,
    UnexpectedFile,
    Directory,
    ReparsePoint
}

internal sealed record SqlStagingEntry(
    string Name,
    string FullPath,
    SqlStagingEntryKind Kind,
    long? SizeBytes);

internal sealed record SqlStagingInspection(
    string DirectoryPath,
    IReadOnlyList<SqlStagingEntry> Entries)
{
    public bool IsEmpty => Entries.Count == 0;

    public bool RequiresRecovery => !IsEmpty;
}

internal sealed class SqlStagingRecoveryInspector
{
    private readonly string _stagingDirectory;

    internal SqlStagingRecoveryInspector(
        string stagingDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            stagingDirectory);

        if (!Path.IsPathFullyQualified(stagingDirectory))
        {
            throw new ArgumentException(
                "Staging directory must be an absolute path.",
                nameof(stagingDirectory));
        }

        _stagingDirectory = Path.GetFullPath(
            stagingDirectory);
    }

    public SqlStagingInspection Inspect()
    {
        // Missing or inaccessible staging is an error,
        // not an indication that staging is empty.
        if (!Directory.Exists(_stagingDirectory))
        {
            throw new DirectoryNotFoundException(
                "SQL staging directory does not exist: " +
                _stagingDirectory);
        }

        var rootAttributes =
            File.GetAttributes(_stagingDirectory);

        if ((rootAttributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                "SQL staging directory is a reparse point.");
        }

        var entries = new List<SqlStagingEntry>();

        foreach (var path in Directory.EnumerateFileSystemEntries(
                     _stagingDirectory,
                     "*",
                     SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(path);

            var attributes = File.GetAttributes(path);

            SqlStagingEntryKind kind;
            long? size = null;

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                kind = SqlStagingEntryKind.ReparsePoint;
            }
            else if ((attributes & FileAttributes.Directory) != 0)
            {
                kind = SqlStagingEntryKind.Directory;
            }
            else if (IsGuidBackupFileName(name))
            {
                kind = SqlStagingEntryKind.CandidateBackup;

                size = new FileInfo(path).Length;
            }
            else
            {
                kind = SqlStagingEntryKind.UnexpectedFile;
            }

            entries.Add(new SqlStagingEntry(
                name,
                path,
                kind,
                size));
        }

        return new SqlStagingInspection(
            _stagingDirectory,
            entries
                .OrderBy(
                    x => x.Name,
                    StringComparer.OrdinalIgnoreCase)
                .ToArray());
    }

    public void RequireEmptyStaging()
    {
        var inspection = Inspect();

        if (inspection.RequiresRecovery)
        {
            throw new InvalidOperationException(
                "SQL plaintext staging requires recovery " +
                "inspection. Found " +
                inspection.Entries.Count +
                " entries. No files were modified.");
        }
    }

    private static bool IsGuidBackupFileName(
        string name)
    {
        if (!name.EndsWith(
                ".bak",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var stem = name[..^4];

        return stem.Length == 32 &&
               Guid.TryParseExact(
                   stem,
                   "N",
                   out _);
    }
}
