using System.Text.Json;
using BSIMS.Data;
using BSIMS.Models.Audit;

namespace BSIMS.Services.Audit;

/// <summary>
/// Entity Framework implementation of <see cref="IAuditService"/>.
/// </summary>
/// <remarks>
/// Saving calls <c>SaveChangesAsync</c> on the shared, request-scoped <see cref="AppDbContext"/>.
/// Callers should therefore log after their own changes are saved, so the audit
/// write does not commit unrelated pending changes by accident.
/// </remarks>
public class AuditService(AppDbContext db) : IAuditService
{
    // Web defaults give camelCase property names, matching the rule configuration JSON.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task LogAsync(
        string? userId,
        string action,
        AuditOutcome outcome,
        string? entityType = null,
        string? entityId = null,
        object? details = null,
        CancellationToken cancellationToken = default)
    {
        var entry = new AuditLog
        {
            UserId = userId,
            Action = action,
            Outcome = outcome,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details, JsonOptions),
            CreatedAt = DateTime.UtcNow
        };

        db.AuditLogs.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }
}