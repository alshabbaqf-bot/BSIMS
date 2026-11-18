namespace BSIMS.Services.Import;

/// <summary>
/// One row exactly as read from the file, before any validation.
/// </summary>
/// <param name="LineNumber">Physical line in the file (header = 1).</param>
/// <param name="Fields">Cell values as trimmed text.</param>
/// <param name="RawLine">The original line, kept so a failed row can be stored as it was.</param>
public sealed record TextRow(int LineNumber, IReadOnlyList<string> Fields, string RawLine);