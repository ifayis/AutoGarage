
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupRecoveryAssessmentTests
{
    private sealed class Context : IDisposable
    {
        public string Root { get; }
        public string Staging { get; }

        public SqlBackupRecoveryJournal Journal { get; }
        public SqlStagingRecoveryInspector Inspector { get; }

        public string MutexName { get; } =
            @"Global\AutoGarage.C76B6." +
            Guid.NewGuid().ToString("N");

        public Context()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-C76B6-" +
                Guid.NewGuid().ToString("N"));

            Staging = Path.Combine(Root, "SqlStaging");
            var recovery = Path.Combine(Root, "Recovery");

            Directory.CreateDirectory(Staging);
            Directory.CreateDirectory(recovery);

            Journal = new SqlBackupRecoveryJournal(recovery);
            Inspector = new SqlStagingRecoveryInspector(
                Staging);
        }

        public (Guid Id, string FilePath) Begin(
            bool attachIdentity)
        {
            var fileName =
                Guid.NewGuid().ToString("N") + ".bak";

            var id = Journal.Begin(
                "AutoGarage_BackupTests",
                fileName);

            if (attachIdentity)
            {
                Journal.AttachExecutionIdentity(
                    id,
                    new SqlBackupExecutionIdentity(
                        SessionId: 72,
                        ConnectionId: Guid.NewGuid(),
                        SessionLoginTime: new DateTime(
                            2026, 12, 16, 10, 0, 0),
                        ServerName: @"LOCALHOST\SQLEXPRESS",
                        ServerStartTime: new DateTime(
                            2026, 12, 16, 9, 0, 0)));
            }

            var path = Path.Combine(Staging, fileName);
            File.WriteAllBytes(
                path, new byte[] { 10, 20, 30 });

            return (id, path);
        }

        public SqlBackupRecoveryAssessmentService Service(
            SqlBackupTerminationStatus status)
        {
            return new SqlBackupRecoveryAssessmentService(
                Journal,
                Inspector,
                _ => Task.FromResult(status),
                MutexName);
        }

        public void Dispose()
        {
            // Unique, synthetic test directory only.
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    [Fact]
    public async Task SQL165_EmptyRecovery_IsClean()
    {
        using var context = new Context();

        var result = await context.Service(
            SqlBackupTerminationStatus.Confirmed)
            .AssessAsync();

        Assert.Equal(
            SqlBackupRecoveryAssessmentStatus.Clean,
            result.Status);

        Assert.True(result.CanStartNewBackup);
        Assert.False(result.CanDeletePlaintext);
    }

    [Fact]
    public async Task SQL166_MissingIdentity_BlocksRecovery()
    {
        using var context = new Context();

        var (_, path) = context.Begin(
            attachIdentity: false);

        var result = await context.Service(
            SqlBackupTerminationStatus.Confirmed)
            .AssessAsync();

        Assert.Equal(
            SqlBackupRecoveryAssessmentStatus
                .MissingExecutionIdentity,
            result.Status);

        Assert.False(result.CanStartNewBackup);
        Assert.False(result.CanDeletePlaintext);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task SQL167_UnconfirmedTermination_BlocksRecovery()
    {
        using var context = new Context();

        var (_, path) = context.Begin(
            attachIdentity: true);

        var result = await context.Service(
            SqlBackupTerminationStatus.TimedOut)
            .AssessAsync();

        Assert.Equal(
            SqlBackupRecoveryAssessmentStatus
                .TerminationNotConfirmed,
            result.Status);

        Assert.False(result.CanStartNewBackup);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task SQL168_ConfirmedTermination_StillRequiresReview()
    {
        using var context = new Context();

        var (id, path) = context.Begin(
            attachIdentity: true);

        var result = await context.Service(
            SqlBackupTerminationStatus.Confirmed)
            .AssessAsync();

        Assert.Equal(
            id,
            result.OperationId);

        Assert.Equal(
            SqlBackupRecoveryAssessmentStatus
                .RequiresAdministratorReview,
            result.Status);

        Assert.False(result.CanStartNewBackup);
        Assert.False(result.CanDeletePlaintext);
        Assert.True(File.Exists(path));

        Assert.Equal(
            SqlBackupJournalState.Pending,
            Assert.Single(context.Journal.Inspect()).State);
    }

    [Fact]
    public async Task SQL169_UnexpectedFile_IsPreserved()
    {
        using var context = new Context();

        var unexpected = Path.Combine(
            context.Staging,
            "unknown.tmp");

        File.WriteAllText(unexpected, "preserve");

        var result = await context.Service(
            SqlBackupTerminationStatus.Confirmed)
            .AssessAsync();

        Assert.Equal(
            SqlBackupRecoveryAssessmentStatus
                .UnexpectedStagingEntry,
            result.Status);

        Assert.False(result.CanStartNewBackup);
        Assert.False(result.CanDeletePlaintext);

        Assert.Equal(
            "preserve",
            File.ReadAllText(unexpected));
    }
}
