using System.Globalization;
using BSIMS.Services.Inventory;

namespace BSIMS.Services.Import;

/// <summary>
/// Converts one text row of the extract into a typed <see cref="StatusChangeRow"/>.
/// </summary>
public static class StatusRowConverter
{
    // (for me) Simplest version: fixed column positions (extract order) and exceptions on bad values.
    // Step 6 reads the positions from the header row; Step 7 turns exceptions into row errors.
    private const int AuditIdIndex = 0;
    private const int PhoneNumberIndex = 1;
    private const int StateIdIndex = 2;
    private const int ModifiedTimeIndex = 3;
    private const int NumberTypeIndex = 4;
    private const int CustomerIdIndex = 5;
    private const int PoolTypeIndex = 6;
    private const int IsBtcNumberIndex = 7;
    private const int VanityCategoryIndex = 8;

    /// <summary>Converts a data row (not the header) into typed values.</summary>
    /// <exception cref="FormatException">A value is missing or has the wrong format.</exception>
    public static StatusChangeRow Convert(TextRow row)
    {
        var fields = row.Fields;

        var phoneNumber = PhoneNumberNormalizer.Normalize(fields[PhoneNumberIndex])
            ?? throw new FormatException($"Line {row.LineNumber}: invalid phone number.");

        // MOD_T is Unix seconds; .UtcDateTime marks it as UTC, which Npgsql requires for timestamptz.
        var changedAtUtc = DateTimeOffset
            .FromUnixTimeSeconds(ParseLong(fields[ModifiedTimeIndex]))
            .UtcDateTime;

        return new StatusChangeRow(
            LineNumber: row.LineNumber,
            AuditId: ParseLong(fields[AuditIdIndex]),
            PhoneNumber: phoneNumber,
            StateId: ParseInt(fields[StateIdIndex]),
            ChangedAtUtc: changedAtUtc,
            NumberTypeId: ParseInt(fields[NumberTypeIndex]),
            CustomerId: EmptyToNull(fields[CustomerIdIndex]),
            PoolType: EmptyToNull(fields[PoolTypeIndex]),
            IsBtcNumber: ParseFlag(fields[IsBtcNumberIndex], row.LineNumber),
            VanityCategory: EmptyToNull(fields[VanityCategoryIndex]) is { } vanity ? ParseInt(vanity) : null);
    }

    // File data is parsed with InvariantCulture so the result never depends on server settings.
    private static long ParseLong(string text) => long.Parse(text, CultureInfo.InvariantCulture);
    private static int ParseInt(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>Optional columns: an empty cell means "no value" and is stored as NULL.</summary>
    private static string? EmptyToNull(string text) => text.Length == 0 ? null : text;

    /// <summary>IS_BTC_NUMBER is 1 (Batelco number) or 0 (ported-in/other).</summary>
    private static bool ParseFlag(string text, int lineNumber) => text switch
    {
        "1" => true,
        "0" => false,
        _ => throw new FormatException($"Line {lineNumber}: IS_BTC_NUMBER must be 1 or 0.")
    };
}