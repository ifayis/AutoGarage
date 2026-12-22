
namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed record BackupScheduledRecoveryEvidence(
    Guid ScheduledRunId,
    Guid? IntendedBackupHistoryId,
    string CatalogClassification,
    string JournalClassification,
    bool CatalogReportsCompletion,
    bool JournalReportsFinalization,
    bool RequiresManualReview,
    string Message);

internal sealed class BackupScheduledRecoveryEvidenceInspector
{
    private readonly BackupScheduledRecoveryInspector _catalogInspector;
    private readonly BackupScheduledJournalVerifier _journalVerifier;

    public BackupScheduledRecoveryEvidenceInspector(
        BackupScheduledRecoveryInspector catalogInspector,
        BackupScheduledJournalVerifier journalVerifier)
    {
        _catalogInspector = catalogInspector
            ?? throw new ArgumentNullException(
                nameof(catalogInspector));

        _journalVerifier = journalVerifier
            ?? throw new ArgumentNullException(
                nameof(journalVerifier));
    }

    internal async Task<IReadOnlyList<BackupScheduledRecoveryEvidence>>
        InspectAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var assessments =
            await _catalogInspector.InspectAsync(
                cancellationToken);

        var results =
            new List<BackupScheduledRecoveryEvidence>();

        foreach (var assessment in assessments)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var intendedId =
                assessment.IntendedBackupHistoryId;

            if (!intendedId.HasValue ||
                intendedId.Value == Guid.Empty)
            {
                results.Add(new BackupScheduledRecoveryEvidence(
                    assessment.ScheduledRunId,
                    intendedId,
                    assessment.Classification,
                    "NotInspected",
                    false,
                    false,
                    true,
                    "Missing reserved backup ID. " +
                    "SQL journal cannot be correlated."));

                continue;
            }

            var journal = _journalVerifier.Inspect(
                intendedId.Value,
                cancellationToken);

            var catalogCompleted =
                assessment.Classification == "CatalogCompleted";

            var journalFinalized =
                journal.IsFinalized;

            var message =
                catalogCompleted && journalFinalized
                    ? "Catalog and SQL journal report completion. " +
                      "Encrypted package verification is still required."
                    : "Scheduled backup recovery remains unresolved. " +
                      "Do not retry or mark completed automatically.";

            results.Add(new BackupScheduledRecoveryEvidence(
                assessment.ScheduledRunId,
                intendedId,
                assessment.Classification,
                journal.Classification,
                catalogCompleted,
                journalFinalized,
                true,
                message));
        }

        return results;
    }
}
