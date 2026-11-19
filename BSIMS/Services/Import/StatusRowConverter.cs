using System.Globalization;
using BSIMS.Services.Inventory;

namespace BSIMS.Services.Import;

/// <summary>
/// Checks the header of the extract and converts each text row into a typed <see cref="ParsedRow"/>.
/// </summary>
public static class StatusRowConverter
{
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
}