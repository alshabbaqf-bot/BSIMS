namespace BSIMS.Services.Detection;

/// <summary>
/// Runs anomaly detection over the stored status history and records each run.
/// </summary>
public interface IDetectionService
{
    /// <summary>
    /// Runs detection for all numbers, started manually by a user.
    /// </summary>
    /// <param name="userId">Id of the user who started the run.</param>
    /// <returns>The Id of the new detection run.</returns>
    Task<long> RunManualAsync(string userId);
    
    /// <summary>
    /// Runs detection for the numbers in one import batch, each with its full history.
    /// </summary>
    /// <param name="importBatchId">The batch whose numbers are checked.</param>
    /// <param name="userId">Id of the user who uploaded the file (or retried the detection).</param>
    /// <returns>The Id of the new detection run.</returns>
    Task<long> RunForImportAsync(long importBatchId, string userId);
}