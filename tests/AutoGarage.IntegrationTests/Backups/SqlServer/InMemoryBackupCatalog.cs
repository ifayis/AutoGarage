
using System.Collections.Concurrent;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

internal sealed class InMemoryBackupCatalog : IBackupCatalogService
{
    private readonly ConcurrentDictionary<Guid, BackupHistory>
        _entries = new();

    public Task UpsertAsync(
        BackupHistory entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();

        // Copy to simulate a persistence boundary.
        _entries.AddOrUpdate(
            entry.BackupHistoryId,
            _ => Clone(entry),
            (_, _) => Clone(entry));

        return Task.CompletedTask;
    }

    public Task<BackupHistory?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(
            _entries.TryGetValue(id, out var entry)
                ? Clone(entry)
                : null);
    }

    public Task<IReadOnlyList<BackupHistory>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<BackupHistory> result = _entries.Values
            .Select(Clone)
            .ToList();

        return Task.FromResult(result);
    }

    private static BackupHistory Clone(BackupHistory source)
    {
        var copy = new BackupHistory();

        foreach (var property in typeof(BackupHistory)
            .GetProperties()
            .Where(x => x.CanRead && x.CanWrite))
        {
            property.SetValue(copy, property.GetValue(source));
        }

        return copy;
    }
}
