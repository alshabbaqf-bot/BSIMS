using System.Globalization;
using BSIMS.Services.Inventory;
using System.Diagnostics.CodeAnalysis;
using Columns = BSIMS.Services.Import.StatusHistoryFileColumns;

namespace BSIMS.Services.Import;

/// <summary>
/// Checks the header of the extract and converts each text row into a typed <see cref="ParsedRow"/>,
/// collecting readable problems instead of throwing for bad values.
/// </summary>
public static class StatusRowConverter
{
    // Match the column lengths in StatusHistory, so a too-long value fails only its row, not the save.
    private const int CustomerIdMaxLength = 50;
    private const int PoolTypeMaxLength = 30;

    // Earliest accepted MOD_T. Older or far-future values usually mean a wrong export
    // (for example milliseconds instead of seconds).
    private static readonly DateTimeOffset EarliestChangeTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    
    /// <summary>
    /// Checks the header row and returns each column's position, found by name (any order).
    /// The header must contain every expected column exactly once and nothing else.
    /// </summary>
    /// <exception cref="InvalidImportFileException">The header is missing, repeating or adding columns.</exception>
    public static IReadOnlyDictionary<string, int> ReadHeader(TextRow header)
    {
        // Case-insensitive: "audit_id" (e.g. a PostgreSQL export) is accepted as AUDIT_ID.
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var problems = new List<string>();

        for (var index = 0; index < header.Fields.Count; index++)
        {
            var name = header.Fields[index];

            if (name.Length == 0)
                problems.Add($"column {index + 1} has no name");
            else if (!StatusHistoryFileColumns.All.Contains(name, StringComparer.OrdinalIgnoreCase))
                problems.Add($"unexpected column \"{name}\"");
            else if (!positions.TryAdd(name, index))
                problems.Add($"column {name} appears more than once");
        }

        var missing = StatusHistoryFileColumns.All.Where(column => !positions.ContainsKey(column)).ToList();
        if (missing.Count > 0)
            problems.Add($"missing {string.Join(", ", missing)}");

        // All problems are reported together, so the user can fix the file in one go.
        if (problems.Count > 0)
            throw new InvalidImportFileException(
                $"The header row is not valid: {string.Join("; ", problems)}. " +
                $"Expected exactly these columns: {string.Join(", ", StatusHistoryFileColumns.All)}.");

        return positions;
    }
    
    /// <summary>
    /// Checks a data row and converts it to typed values, finding each column by name.
    /// Returns false with every problem of the row when any value is invalid.
    /// </summary>
    /// <param name="positions">Column positions returned by <see cref="ReadHeader"/>.</param>
    public static bool TryConvert(
        TextRow row,
        IReadOnlyDictionary<string, int> positions,
        [NotNullWhen(true)] out ParsedRow? parsedRow,
        [NotNullWhen(false)] out string? error)
    {
        parsedRow = null;

        // With a different number of values, fields cannot be matched to columns safely.
        if (row.Fields.Count != positions.Count)
        {
            error = $"expected {positions.Count} values but found {row.Fields.Count}";
            return false;
        }

        // Looks a value up by column name, so the column order in the file does not matter.
        string Field(string column) => row.Fields[positions[column]];

        var problems = new List<string>();

        var auditId = ReadRequiredLong(Field(Columns.AuditId), Columns.AuditId, problems);
        var phoneNumber = ReadPhoneNumber(Field(Columns.PhoneNumber), problems);
        var stateId = ReadRequiredInt(Field(Columns.StateId), Columns.StateId, problems);
        var changedAtUtc = ReadChangeTime(Field(Columns.ModifiedTime), problems);
        var numberTypeId = ReadRequiredInt(Field(Columns.NumberType), Columns.NumberType, problems);
        var customerId = ReadOptionalText(Field(Columns.CustomerId), Columns.CustomerId, CustomerIdMaxLength, problems);
        var poolType = ReadOptionalText(Field(Columns.PoolType), Columns.PoolType, PoolTypeMaxLength, problems);
        var isBtcNumber = ReadFlag(Field(Columns.IsBtcNumber), problems);
        var vanityCategory = ReadOptionalInt(Field(Columns.VanityCategory), Columns.VanityCategory, problems);

        // All problems of the row are reported together.
        if (problems.Count > 0)
        {
            error = string.Join("; ", problems);
            return false;
        }

        // No problems, so every required value above has been set.
        parsedRow = new ParsedRow(
            LineNumber: row.LineNumber,
            AuditId: auditId!.Value,
            PhoneNumber: phoneNumber!,
            StateId: stateId!.Value,
            ChangedAtUtc: changedAtUtc!.Value,
            NumberTypeId: numberTypeId!.Value,
            CustomerId: customerId,
            PoolType: poolType,
            IsBtcNumber: isBtcNumber!.Value,
            VanityCategory: vanityCategory);
        error = null;
        return true;
    }
    
    // Each Read… helper returns the value, or null after adding a readable problem to the list.
    // They never throw: a bad value is expected in file data, not exceptional.

    private static long? ReadRequiredLong(string text, string column, List<string> problems)
    {
        if (text.Length == 0)
        {
            problems.Add($"{column} is required");
            return null;
        }

        // NumberStyles.None: plain digits only (no sign, spaces or separators), as IDs never have them.
        if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            return value;

        problems.Add($"{column} must be a whole number, found \"{text}\"");
        return null;
    }

    private static int? ReadRequiredInt(string text, string column, List<string> problems)
    {
        if (text.Length == 0)
        {
            problems.Add($"{column} is required");
            return null;
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            return value;

        problems.Add($"{column} must be a whole number, found \"{text}\"");
        return null;
    }

    /// <summary>Optional whole number: empty is valid (returns null without a problem).</summary>
    private static int? ReadOptionalInt(string text, string column, List<string> problems) =>
        text.Length == 0 ? null : ReadRequiredInt(text, column, problems);

    /// <summary>Optional text: empty becomes NULL; longer than the column allows is a problem.</summary>
    private static string? ReadOptionalText(string text, string column, int maxLength, List<string> problems)
    {
        if (text.Length == 0)
            return null;

        if (text.Length > maxLength)
            problems.Add($"{column} is longer than {maxLength} characters");

        return text;
    }

    private static string? ReadPhoneNumber(string text, List<string> problems)
    {
        if (text.Length == 0)
        {
            problems.Add($"{StatusHistoryFileColumns.PhoneNumber} is required");
            return null;
        }

        var phoneNumber = PhoneNumberNormalizer.Normalize(text);
        if (phoneNumber is null)
            problems.Add($"{StatusHistoryFileColumns.PhoneNumber} \"{text}\" is not a valid 8-digit Bahraini number");

        return phoneNumber;
    }

    /// <summary>MOD_T: Unix seconds between 2000-01-01 and tomorrow, returned as a UTC DateTime.</summary>
    private static DateTime? ReadChangeTime(string text, List<string> problems)
    {
        var seconds = ReadRequiredLong(text, StatusHistoryFileColumns.ModifiedTime, problems);
        if (seconds is null)
            return null;

        var latest = DateTimeOffset.UtcNow.AddDays(1);
        if (seconds < EarliestChangeTime.ToUnixTimeSeconds() || seconds > latest.ToUnixTimeSeconds())
        {
            problems.Add($"{StatusHistoryFileColumns.ModifiedTime} {seconds} is not a date between 2000 and today " +
                         "(it must be Unix time in seconds, not milliseconds)");
            return null;
        }

        // .UtcDateTime marks it as UTC, which Npgsql requires for timestamptz.
        return DateTimeOffset.FromUnixTimeSeconds(seconds.Value).UtcDateTime;
    }

    /// <summary>IS_BTC_NUMBER: 1 (Batelco number) or 0 (ported-in/other).</summary>
    private static bool? ReadFlag(string text, List<string> problems)
    {
        switch (text)
        {
            case "1": return true;
            case "0": return false;
            default:
                problems.Add($"{StatusHistoryFileColumns.IsBtcNumber} must be 1 or 0, found \"{text}\"");
                return null;
        }
    }
}