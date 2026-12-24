using System.ComponentModel.DataAnnotations;
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups;

public sealed class BackupCatalogService :
    IBackupCatalogService,
    IBackupHistoryQueryService
{
    private readonly IBackupHistoryRepository _repository;
    private readonly AutoGarageDbContext _context;

    public BackupCatalogService(
        IBackupHistoryRepository repository,
        AutoGarageDbContext context)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));

        _context = context ??
            throw new ArgumentNullException(nameof(context));
    }

    public Task UpsertAsync(
        BackupHistory entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return _repository.UpsertAsync(
            entry,
            cancellationToken);
    }

    public Task<BackupHistory?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public async Task<IReadOnlyList<BackupHistory>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.BackupStartedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupHistoryPagedResponse> GetHistoryAsync(
        BackupHistoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        IQueryable<BackupHistory> query =
            _context.BackupHistories
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

        if (request.BackupType.HasValue)
        {
            var backupType =
                request.BackupType.Value.ToString();

            query = query.Where(
                x => x.BackupType == backupType);
        }

        if (request.Status.HasValue)
        {
            var status =
                request.Status.Value.ToString();

            query = query.Where(
                x => x.Status == status);
        }

        if (request.FromDate.HasValue)
        {
            var fromUtc =
                request.FromDate.Value.UtcDateTime;

            query = query.Where(
                x => x.BackupStartedAt >= fromUtc);
        }

        if (request.ToDate.HasValue)
        {
            var toUtc =
                request.ToDate.Value.UtcDateTime;

            query = query.Where(
                x => x.BackupStartedAt <= toUtc);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var result = new BackupHistoryPagedResponse
        {
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        var offset =
            ((long)request.Page - 1L) * request.PageSize;

        if (offset >= totalCount)
        {
            return result;
        }

        var pageQuery = query
            .OrderByDescending(x => x.BackupStartedAt)
            .ThenByDescending(x => x.BackupHistoryId)
            .Skip((int)offset)
            .Take(request.PageSize);

        result.Items = await ProjectHistory(pageQuery)
            .ToListAsync(cancellationToken);

        return result;
    }

    public async Task<BackupHistoryResponse?> GetDetailsAsync(
        Guid backupHistoryId,
        CancellationToken cancellationToken = default)
    {
        BackupValidation.RequireBackupId(backupHistoryId);

        cancellationToken.ThrowIfCancellationRequested();

        var query = _context.BackupHistories
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.BackupHistoryId == backupHistoryId);

        return await ProjectHistory(query)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static IQueryable<BackupHistoryResponse> ProjectHistory(
        IQueryable<BackupHistory> query)
    {
        return query.Select(x => new BackupHistoryResponse
        {
            BackupHistoryId = x.BackupHistoryId,

            BackupFileName = GetSafeFileName(
                x.BackupFileName),

            BackupType = ParseBackupType(
                x.BackupType),

            Status = ParseBackupStatus(
                x.Status),

            BackupStartedAt = x.BackupStartedAt,
            BackupCompletedAt = x.BackupCompletedAt,

            IsSuccessful = x.IsSuccessful,
            FailureCode = x.FailureCode,

            FileSizeBytes = x.FileSizeBytes,
            Sha256Checksum = x.Sha256Checksum,

            PackageFormatVersion = x.PackageFormatVersion,
            ApplicationVersion = x.ApplicationVersion,
            SqlServerVersion = x.SqlServerVersion,
            LatestMigration = x.LatestMigration,

            IncludesDatabase = x.IncludesDatabase,

            IncludesApplicationFiles =
                x.IncludesApplicationFiles,

            IsEncrypted = x.IsEncrypted,
            IsVerified = x.IsVerified,
            VerifiedAt = x.VerifiedAt,

            IsExternalCopyCreated =
                x.IsExternalCopyCreated,

            IsMonthlyRecoveryPoint =
                x.IsMonthlyRecoveryPoint,

            IsProtected = x.IsProtected,
            RetainUntilUtc = x.RetainUntilUtc,
            CreatedBy = x.CreatedBy
        });
    }

    private static BackupType? ParseBackupType(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (Enum.TryParse<BackupType>(
                value,
                ignoreCase: true,
                out var result) &&
            Enum.IsDefined(result))
        {
            return result;
        }

        return null;
    }

    private static BackupStatus? ParseBackupStatus(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (Enum.TryParse<BackupStatus>(
                value,
                ignoreCase: true,
                out var result) &&
            Enum.IsDefined(result))
        {
            return result;
        }

        return null;
    }

    private static string GetSafeFileName(
        string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        var normalized = fileName.Replace('\\', '/');

        var name = Path.GetFileName(normalized);

        if (string.IsNullOrWhiteSpace(name) ||
            name is "." or ".." ||
            name.Contains(':') ||
            name.Any(char.IsControl))
        {
            return string.Empty;
        }

        return name;
    }
}