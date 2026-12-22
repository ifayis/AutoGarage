
namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal static class BackupScheduleCalculator
{
    internal static DateTimeOffset GetNextOccurrence(
        DateTimeOffset nowUtc,
        TimeOnly scheduledTime,
        string timeZoneId)
    {
        var zone = ResolveTimeZone(timeZoneId);

        var utcNow = nowUtc.ToUniversalTime();
        var localNow = TimeZoneInfo.ConvertTime(utcNow, zone);

        var localDate = DateOnly.FromDateTime(localNow.DateTime);

        for (var day = 0; day < 3; day++)
        {
            var date = localDate.AddDays(day);

            var candidate = date.ToDateTime(
                scheduledTime,
                DateTimeKind.Unspecified);

            var nextUtc = ConvertLocalToUtc(candidate, zone);

            if (nextUtc > utcNow)
                return nextUtc;
        }

        throw new InvalidOperationException(
            "Unable to calculate the next scheduled backup.");
    }

    internal static DateTimeOffset GetOccurrenceForDate(
        DateOnly date,
        TimeOnly scheduledTime,
        string timeZoneId)
    {
        var zone = ResolveTimeZone(timeZoneId);

        var local = date.ToDateTime(
            scheduledTime,
            DateTimeKind.Unspecified);

        return ConvertLocalToUtc(local, zone);
    }

    private static TimeZoneInfo ResolveTimeZone(
        string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            throw new ArgumentException(
                "Backup timezone is required.",
                nameof(timeZoneId));
        }

        var normalized = timeZoneId.Trim();

        if (OperatingSystem.IsWindows() &&
            string.Equals(
                normalized,
                "Asia/Muscat",
                StringComparison.OrdinalIgnoreCase))
        {
            normalized = "Arabian Standard Time";
        }

        return TimeZoneInfo.FindSystemTimeZoneById(normalized);
    }

    private static DateTimeOffset ConvertLocalToUtc(
        DateTime local,
        TimeZoneInfo zone)
    {
        if (zone.IsInvalidTime(local))
        {
            throw new InvalidOperationException(
                "Scheduled time is invalid in the selected timezone.");
        }

        if (zone.IsAmbiguousTime(local))
        {
            throw new InvalidOperationException(
                "Scheduled time is ambiguous in the selected timezone.");
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(local, zone);

        return new DateTimeOffset(utc, TimeSpan.Zero);
    }
}
