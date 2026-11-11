using BSIMS.Models.Audit;

namespace BSIMS.Services.Audit;

/// <summary>
/// Records important user and system actions in the audit log.
/// </summary>
public interface IAuditService
{
    /// <summary>
    /// Writes one audit entry and saves it immediately.
    /// </summary>
    /// <param name="userId">The acting user, or <c>null</c> for an unknown user or a system action.</param>
    /// <param name="action">One of the <see cref="AuditActions"/> constants.</param>
    /// <param name="outcome">Whether the action succeeded or failed.</param>
    /// <param name="entityType">Type of the affected record, e.g. "User" or "Anomaly".</param>
    /// <param name="entityId">Key of the affected record.</param>
    /// <param name="details">Optional extra data; serialised to JSON and stored as <c>jsonb</c>.</param>
    /// <param name="cancellationToken">Cancels the database write.</param>
    Task LogAsync(
        string? userId,
        string action,
        AuditOutcome outcome,
        string? entityType = null,
        string? entityId = null,
        object? details = null,
        CancellationToken cancellationToken = default);
}