using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
[Trait("Category", "SqlServerBackup")]
public sealed class SqlBackupFailureTests
{
    [Fact]
    public async Task SQL23_PreCancelledBackup_CreatesNoFile()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            context.Service.CreateFullBackupAsync(
                path,
                cancellation.Token));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL24_CancellationWhileWaitingForLock_IsHandled()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        var operationLock =
            new SqlBackupOperationLock();

        using var heldLock =
            await operationLock.AcquireAsync();

        using var cancellation =
            new CancellationTokenSource();

        var backupTask =
            context.Service.CreateFullBackupAsync(
                path,
                cancellation.Token);

        Assert.False(backupTask.IsCompleted);

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () =>
                await backupTask.WaitAsync(
                    TimeSpan.FromSeconds(10)));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL25_IncompleteBackupFile_CanBeCleaned()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        // Simulate an incomplete native backup.

        await File.WriteAllBytesAsync(
            path,
            new byte[] { 1, 2, 3, 4 });

        Assert.True(File.Exists(path));

        await context.Cleanup.DeleteAsync(path);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL26_ConcurrentSameDestination_OnlyOneSucceeds()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        var secondService =
            new SqlServerBackupService(
                context.ConnectionFactory,
                context.PathValidator,
                context.SqlOptions);

        var firstTask = Record.ExceptionAsync(() =>
            context.Service.CreateFullBackupAsync(path));

        var secondTask = Record.ExceptionAsync(() =>
            secondService.CreateFullBackupAsync(path));

        var results = await Task.WhenAll(
            firstTask,
            secondTask);

        Assert.Single(
            results.Where(result => result is null));

        var failure = Assert.Single(
            results.Where(result => result is not null));

        Assert.IsAssignableFrom<IOException>(failure);

        Assert.True(File.Exists(path));

        await context.Service.VerifyAsync(path);
    }

    [Fact]
    public async Task SQL27_ExistingFile_IsNotOverwrittenOrDeleted()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        var original =
            new byte[] { 10, 20, 30, 40, 50 };

        await File.WriteAllBytesAsync(
            path,
            original);

        await Assert.ThrowsAsync<IOException>(() =>
            context.Service.CreateFullBackupAsync(path));

        Assert.True(File.Exists(path));

        var current =
            await File.ReadAllBytesAsync(path);

        Assert.Equal(original, current);
    }

    [Fact]
    public async Task SQL28_Restore_RemainsDisabled()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        await Assert.ThrowsAsync<NotSupportedException>(
            async () =>
                await context.Service.RestoreAsync(path));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL38_EmptyReservedFile_CanBeCleaned()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        await File.WriteAllBytesAsync(
            path,
            Array.Empty<byte>());

        await context.Cleanup.DeleteAsync(path);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL39_CleanupOfMissingFile_IsSafe()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        Assert.False(File.Exists(path));

        await context.Cleanup.DeleteAsync(path);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL40_LockedFile_IsNotDeleted()
    {
        await using var context =
            new SqlBackupTestContext();

        var path = context.NewBackupPath();

        await File.WriteAllBytesAsync(
            path,
            new byte[] { 1, 2, 3 });

        using (var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            await Assert.ThrowsAnyAsync<IOException>(() =>
                context.Cleanup.DeleteAsync(path));

            Assert.True(File.Exists(path));
        }

        await context.Cleanup.DeleteAsync(path);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SQL41_LockRelease_AllowsNextOperation()
    {
        var operationLock =
            new SqlBackupOperationLock();

        var firstHandle =
            await operationLock.AcquireAsync();

        firstHandle.Dispose();

        // Repeated disposal must not release
        // the semaphore more than once.

        firstHandle.Dispose();

        using var cancellation =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(5));

        using var secondHandle =
            await operationLock.AcquireAsync(
                cancellation.Token);

        Assert.NotNull(secondHandle);
    }

    [Fact]
    public async Task SQL42_ConcurrentDifferentDestinations_Succeed()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var firstPath =
            context.NewBackupPath();

        var secondPath =
            context.NewBackupPath();

        await Task.WhenAll(
            context.Service.CreateFullBackupAsync(firstPath),
            context.Service.CreateFullBackupAsync(secondPath));

        Assert.True(File.Exists(firstPath));

        Assert.True(File.Exists(secondPath));

        await context.Service.VerifyAsync(firstPath);

        await context.Service.VerifyAsync(secondPath);
    }

    [Fact]
    public async Task SQL43_PreCancelledVerification_PreservesBackup()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            context.Service.VerifyAsync(
                path,
                cancellation.Token));

        Assert.True(File.Exists(path));

        await context.Service.VerifyAsync(path);
    }

    [Fact]
    public async Task SQL44_InvalidBackupContent_IsRejected()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await File.WriteAllBytesAsync(
            path,
            new byte[4096]);

        await Assert.ThrowsAnyAsync<
            Microsoft.Data.SqlClient.SqlException>(() =>
                context.Service.VerifyAsync(path));

        Assert.True(File.Exists(path));
    }
}