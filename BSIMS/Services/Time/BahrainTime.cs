namespace BSIMS.Services.Time;

/// <summary>
/// Converts stored UTC times to Bahrain local time for display and for calendar-day rules.
/// Times are always stored in UTC; conversion happens only at the edge (views, day counting).
/// </summary>
public static class BahrainTime
{
    // IANA id; looked up once. Bahrain is UTC+3 with no daylight saving.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Bahrain");

    /// <summary>Converts a UTC time (as read from the database) to Bahrain local time.</summary>
    public static DateTime FromUtc(DateTime utcTime) =>
        TimeZoneInfo.ConvertTimeFromUtc(utcTime, Zone);
}