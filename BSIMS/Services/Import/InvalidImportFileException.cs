namespace BSIMS.Services.Import;

/// <summary>
/// The whole file cannot be imported (for example empty or wrong header).
/// The message is written for the user and is shown on the result page;
/// any other exception is treated as a technical error and not shown.
/// </summary>
public sealed class InvalidImportFileException(string message) : Exception(message);