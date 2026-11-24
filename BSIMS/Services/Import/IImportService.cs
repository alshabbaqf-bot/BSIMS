namespace BSIMS.Services.Import;

/// <summary>
/// Imports a status-history extract into the database.
/// </summary>
public interface IImportService
{
    /// <summary>
    /// Imports the file, or returns the earlier import if exactly this file was already imported successfully.
    /// </summary>
    /// <param name="fileStream">File content; the caller opens and closes it.</param>
    /// <param name="fileName">Original file name, stored on the batch.</param>
    /// <param name="userId">Id of the signed-in user who uploaded the file.</param>
    Task<ImportResult> ImportAsync(Stream fileStream, string fileName, string userId);
}