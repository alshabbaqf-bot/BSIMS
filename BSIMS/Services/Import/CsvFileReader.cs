using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;

namespace BSIMS.Services.Import;

/// <summary>
/// Reads a CSV file row by row and returns each row as text fields.
/// Does no validation: checking and converting is the parser's job.
/// </summary>
public sealed class CsvFileReader : ITabularFileReader
{
    /// <inheritdoc />
    public IReadOnlyCollection<string> Extensions { get; } = [".csv"];
    
    /// <summary>
    /// Reads all rows (including the header row) lazily, one at a time.
    /// The caller owns <paramref name="stream"/> and is responsible for closing it.
    /// </summary>
    public IEnumerable<TextRow> ReadRows(Stream stream) 
    {
        
        
        // InvariantCulture: comma delimiter and "." decimals, whatever the server's regional settings.
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            TrimOptions = TrimOptions.Trim,  // " 4 " → "4"
            IgnoreBlankLines = true          // trailing empty lines are not rows
        };

        // detectEncodingFromByteOrderMarks strips the BOM Excel adds to saved CSV files.
        // leaveOpen: the caller opened the stream, so the caller closes it.
        using var textReader = new StreamReader(stream, Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        using var parser = new CsvParser(textReader, configuration);

        while (parser.Read())
        {
            // TextRow = physical line number (correct even if a quoted field spans lines).
            // RawRecord ends with the line break; trim it so the stored text is clean.
            yield return new TextRow(
                parser.RawRow,
                parser.Record ?? [],
                parser.RawRecord.TrimEnd('\r', '\n'));
        }
    }
}