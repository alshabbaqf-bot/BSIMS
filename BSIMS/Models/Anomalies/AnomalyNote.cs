using BSIMS.Models.Identity;

namespace BSIMS.Models.Anomalies;

/// <summary>An investigation note added to an anomaly. Notes are never edited or deleted.</summary>
public class AnomalyNote
{
    public long Id { get; set; }

    public long AnomalyId { get; set; }
    public Anomaly Anomaly { get; set; } = null!;

    public string NoteText { get; set; } = string.Empty;

    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}