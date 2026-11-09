using BSIMS.Models.Identity;

namespace BSIMS.Models.Audit;

/// <summary>Record of an important user or system action (NFR6).</summary>
public class AuditLog
{
    public long Id { get; set; }

    /// <summary>Null for system actions or when the user is unknown (e.g. failed login with a wrong username).</summary>
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    /// <summary>Action name, e.g. Login, ImportFile, UpdateRule, DeactivateUser.</summary>
    public string Action { get; set; } = string.Empty;

    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public AuditOutcome Outcome { get; set; }

    /// <summary>Extra context as JSON (jsonb).</summary>
    public string? DetailsJson { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}