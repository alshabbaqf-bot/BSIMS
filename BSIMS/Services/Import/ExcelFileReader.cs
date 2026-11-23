using System.Globalization;
using System.Text;
using ExcelDataReader;

namespace BSIMS.Services.Import;

/// <summary>
/// Reads .xlsx and .xls files (first worksheet) row by row and turns every cell into the
/// text a CSV file would contain, so both formats go through exactly the same validation.
/// </summary>
public sealed class ExcelFileReader : ITabularFileReader
{
    // Excel keeps 15 significant digits; larger "whole numbers" are already damaged in the file.
    private const double LargestExactWholeNumber = 999_999_999_999_999;

    static ExcelFileReader()
    {
        // Old .xls files store text in Windows code pages, which .NET does not load by default.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> Extensions { get; } = [".xlsx", ".xls"];

    /// <inheritdoc />
    public IEnumerable<TextRow> ReadRows(Stream stream)
    {
        using var excelReader = OpenReader(stream);

        var lineNumber = 0;
        var headerWidth = 0;

        // Read() moves to the next row of the first worksheet, like CsvParser.Read().
        while (excelReader.Read())
        {
            lineNumber++;   // counts every row, so numbers match the row numbers shown in Excel

            var cells = new string[excelReader.FieldCount];
            for (var index = 0; index < cells.Length; index++)
                cells[index] = CellToText(excelReader.GetValue(index));

            var lastFilled = Array.FindLastIndex(cells, cell => cell.Length > 0);
            if (lastFilled < 0)
                continue;   // fully empty row (often left by Excel formatting), like a blank CSV line

            // The header row sets the width; data rows keep any extra filled cell so it is still reported.
            if (headerWidth == 0)
                headerWidth = lastFilled + 1;

            var width = Math.Max(headerWidth, lastFilled + 1);
            var fields = cells.Take(width).ToList();

            // Excel has no "original line", so a CSV-like line is rebuilt for row-error messages.
            yield return new TextRow(lineNumber, fields, string.Join(",", fields));
        }
    }

    /// <summary>Opens the workbook; a damaged or protected file is a whole-file problem.</summary>
    private static IExcelDataReader OpenReader(Stream stream)
    {
        try
        {
            // Detects .xlsx or .xls from the content. LeaveOpen: the caller closes the stream.
            return ExcelReaderFactory.CreateReader(stream, new ExcelReaderConfiguration { LeaveOpen = true });
        }
        catch (Exception)
        {
            throw new InvalidImportFileException(
                "The Excel file could not be read. It may be damaged, password-protected or not a real Excel file.");
        }
    }

    /// <summary>Converts a typed Excel cell into the text a CSV file would contain.</summary>
    private static string CellToText(object? value) => value switch
    {
        null => "",
        string text => text.Trim(),
        // Whole numbers without ".0" or scientific notation (30000001.0 → "30000001").
        double number when number == Math.Floor(number) && Math.Abs(number) <= LargestExactWholeNumber
            => number.ToString("0", CultureInfo.InvariantCulture),
        // Decimals and too-large numbers stay visible as they are, so validation rejects them.
        double number => number.ToString(CultureInfo.InvariantCulture),
        bool flag => flag ? "1" : "0",
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? ""
    };
}