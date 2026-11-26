namespace BSIMS.Services.Import;

/// <summary>
/// Reads one file format (for example CSV or Excel) and returns every row, header included, as text.
/// Adding a format means adding one implementation and registering it; the import itself does not change.
/// </summary>
public interface ITabularFileReader
{
    /// <summary>File extensions this reader handles, lowercase with the dot (for example ".csv").</summary>
    IReadOnlyCollection<string> Extensions { get; }

    /// <summary>Reads all rows lazily. The caller owns the stream and closes it.</summary>
    IEnumerable<TextRow> ReadRows(Stream stream);
}