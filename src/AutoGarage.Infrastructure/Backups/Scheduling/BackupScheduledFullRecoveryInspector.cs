
namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed record BackupScheduledFullRecoveryAssessment(
    Guid ScheduledRunId,
    Guid? IntendedBackupHistoryId,
    string CatalogClassification,
    string JournalClassification,
    string PackageClassification,
    bool AllChecksPassed,
    bool RequiresManualReview,
    string Message);

internal sealed class BackupScheduledFullRecoveryInspector
{
    private readonly BackupScheduledRecoveryEvidenceInspector
        _evidenceInspector;

    private readonly BackupScheduledPackageVerifier
        _packageVerifier;

    public BackupScheduledFullRecoveryInspector(
        BackupScheduledRecoveryEvidenceInspector evidenceInspector,
        BackupScheduledPackageVerifier packageVerifier)
    {
        _evidenceInspector = evidenceInspector
            ?? throw new ArgumentNullException(
                nameof(evidenceInspector));

        _packageVerifier = packageVerifier
            ?? throw new ArgumentNullException(
                nameof(packageVerifier));
    }

    internal async Task<
        IReadOnlyList<BackupScheduledFullRecoveryAssessment>>
        InspectAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var evidence = await _evidenceInspector.InspectAsync(
            cancellationToken);

        var results =
            new List<BackupScheduledFullRecoveryAssessment>();

        foreach (var item in evidence)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var id = item.IntendedBackupHistoryId;

            // Do not inspect a package without a valid
            // scheduled-run reservation.
            if (!id.HasValue || id.Value == Guid.Empty)
            {
                results.Add(new BackupScheduledFullRecoveryAssessment(
                    item.ScheduledRunId,
                    id,
                    item.CatalogClassification,
                    item.JournalClassification,
                    "NotInspected",
                    false,
                    true,
                    "Reserved backup ID is missing. " +
                    "Manual investigation required."));

                continue;
            }

            // Do not perform expensive package verification
            // unless both earlier evidence layers indicate
            // that finalization was reported.
            if (!item.CatalogReportsCompletion ||
                !item.JournalReportsFinalization)
            {
                results.Add(new BackupScheduledFullRecoveryAssessment(
                    item.ScheduledRunId,
                    id,
                    item.CatalogClassification,
                    item.JournalClassification,
                    "NotInspected",
                    false,
                    true,
                    "Catalog or SQL journal is unresolved. " +
                    "No automatic recovery action permitted."));

                continue;
            }

            // Reuse the existing encrypted-package verifier.
            // Storage, checksum, or decryption exceptions
            // propagate and stop the inspection.
            var package = await _packageVerifier.InspectAsync(
                id.Value,
                cancellationToken);

            var allChecksPassed =
                package.CatalogValid &&
                package.PackageVerified &&
                package.Classification == "PackageVerified" &&
                item.JournalClassification == "JournalFinalized";

            results.Add(new BackupScheduledFullRecoveryAssessment(
                item.ScheduledRunId,
                id,
                item.CatalogClassification,
                item.JournalClassification,
                package.Classification,
                allChecksPassed,
                true,
                allChecksPassed
                    ? "Catalog, SQL journal and encrypted package " +
                      "passed the available verification checks. " +
                      "This is read-only evidence, not permission " +
                      "to update the scheduled-run record."
                    : "Recovery verification is incomplete. " +
                      "Manual investigation required."));
        }

        return results;
    }
}
