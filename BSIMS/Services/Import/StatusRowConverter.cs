using System.Globalization;
using BSIMS.Services.Inventory;

namespace BSIMS.Services.Import;

/// <summary>
/// Checks the header of the extract and converts each text row into a typed <see cref="ParsedRow"/>.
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
    
    /// <summary>Converts a data row into typed values, finding each column by name.</summary>
    /// <param name="positions">Column positions returned by <see cref="ReadHeader"/>.</param>
    /// <exception cref="FormatException">A value is missing or has the wrong format.</exception>
    public static ParsedRow Convert(TextRow row, IReadOnlyDictionary<string, int> positions)
    {
        // Looks a value up by column name, so the column order in the file does not matter.
        string Field(string column) => row.Fields[positions[column]];

        var phoneNumber = PhoneNumberNormalizer.Normalize(Field(StatusHistoryFileColumns.PhoneNumber))
                          ?? throw new FormatException($"Line {row.LineNumber}: invalid phone number.");

        // MOD_T is Unix seconds; .UtcDateTime marks it as UTC, which Npgsql requires for timestamptz.
        var changedAtUtc = DateTimeOffset
            .FromUnixTimeSeconds(ParseLong(Field(StatusHistoryFileColumns.ModifiedTime)))
            .UtcDateTime;

        return new ParsedRow(
            LineNumber: row.LineNumber,
            AuditId: ParseLong(Field(StatusHistoryFileColumns.AuditId)),
            PhoneNumber: phoneNumber,
            StateId: ParseInt(Field(StatusHistoryFileColumns.StateId)),
            ChangedAtUtc: changedAtUtc,
            NumberTypeId: ParseInt(Field(StatusHistoryFileColumns.NumberType)),
            CustomerId: EmptyToNull(Field(StatusHistoryFileColumns.CustomerId)),
            PoolType: EmptyToNull(Field(StatusHistoryFileColumns.PoolType)),
            IsBtcNumber: ParseFlag(Field(StatusHistoryFileColumns.IsBtcNumber), row.LineNumber),
            VanityCategory: EmptyToNull(Field(StatusHistoryFileColumns.VanityCategory)) is { } vanity
                ? ParseInt(vanity)
                : null);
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