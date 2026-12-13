using System.Globalization;
using System.Text;
using BSIMS.Services.Time;
using BSIMS.ViewModels.Anomalies;
using BSIMS.ViewModels.Shared;
using CsvHelper;
using CsvHelper.Configuration;

namespace BSIMS.Services.Anomalies;

/// <summary>
/// Writes anomaly list rows as a CSV file (FR8): the same columns as the list page,
/// readable in Excel and safe to open there.
/// </summary>
public static class AnomalyCsvWriter
{
    private static readonly string[] Headers =
        ["ID", "Number", "Rule", "Severity", "Detected (Bahrain time)", "Status", "Last change (Bahrain time)", "Notes"];

    public static byte[] Write(IEnumerable<AnomalyListItemViewModel> rows)
    {
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            // A cell starting with = + - @ would run as a formula in Excel (CSV injection).
            // Escape puts a ' in front, so Excel shows it as text.
            InjectionOptions = InjectionOptions.Escape
        };

        using var memory = new MemoryStream();

        // UTF-8 with a BOM, so Excel reads the file as UTF-8 instead of guessing the encoding.
        // The writer is closed before the bytes are read, so everything is flushed.
        using (var writer = new StreamWriter(memory, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
        using (var csv = new CsvWriter(writer, configuration))
        {
            foreach (var header in Headers)
            {
                csv.WriteField(header);
            }
            csv.NextRecord();

            foreach (var row in rows)
            {
                csv.WriteField(row.Id);
                csv.WriteField(row.PhoneNumber);
                csv.WriteField(row.RuleName);
                csv.WriteField(row.Severity.ToString());
                csv.WriteField(SortableTime(row.DetectedAtUtc));
                csv.WriteField(UiBadges.Label(row.Status));
                csv.WriteField(row.LastChangedAtUtc is { } changed ? SortableTime(changed) : "");
                csv.WriteField(row.NoteCount);
                csv.NextRecord();
            }
        }

        // ToArray still works on a closed MemoryStream.
        return memory.ToArray();
    }

    // "2026-12-07 16:18": Excel recognises it as a date and sorts it correctly.
    private static string SortableTime(DateTime utc) =>
        BahrainTime.FromUtc(utc).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}