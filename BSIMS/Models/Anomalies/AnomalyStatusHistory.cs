using BSIMS.Models.Identity;

namespace BSIMS.Models.Anomalies;

/// <summary>
/// One workflow status change of an anomaly. The latest row gives who closed it, when and why.
/// </summary>
public class AnomalyStatusHistory
{
    public long Id { get; set; }

    public long AnomalyId { get; set; }
    public Anomaly Anomaly { get; set; } = null!;

    /// <summary>Null for the first row, written when the anomaly is created.</summary>
    public AnomalyWorkflowStatus? PreviousStatus { get; set; }
    public AnomalyWorkflowStatus NewStatus { get; set; }

    /// <summary>Required by the application when NewStatus is Resolved or FalsePositive.</summary>
    public string? Reason { get; set; }

    /// <summary>Null when the change was made by the system.</summary>
    public string? ChangedByUserId { get; set; }
    public ApplicationUser? ChangedByUser { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}