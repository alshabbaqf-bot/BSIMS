using System.Globalization;
using BSIMS.Services.Time;

namespace BSIMS.ViewModels.Shared;

/// <summary>
/// Display formats shared by all pages, so a date or a count looks the same everywhere.
/// </summary>
public static class UiFormat
{
    /// <summary>One date format on every page: "07 Dec 2026, 16:18" in Bahrain time (stored times are UTC).</summary>
    public static string Time(DateTime utc) =>
        BahrainTime.FromUtc(utc).ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Thousands separator independent of the server's language settings: 1,000,000.</summary>
    public static string Count(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}