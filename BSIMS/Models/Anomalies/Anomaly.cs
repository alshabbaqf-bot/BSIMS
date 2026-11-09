using BSIMS.Models.Inventory;
using BSIMS.Models.Rules;

namespace BSIMS.Models.Anomalies;

/// <summary>
/// A problem found by a rule on one number. Stores immutable facts only; values such as
/// the description or closing details are derived from EvidenceJson and AnomalyStatusHistory.
/// </summary>
public class Anomaly
{
    public long Id { get; set; }

    public long InventoryNumberId { get; set; }
    public InventoryNumber InventoryNumber { get; set; } = null!;

    public int RuleVersionId { get; set; }
    public RuleVersion RuleVersion { get; set; } = null!;

    public long DetectionRunId { get; set; }
    public DetectionRun DetectionRun { get; set; } = null!;

    /// <summary>History row where the checked period began (e.g. entering quarantine).</summary>
    public long? StartHistoryId { get; set; }
    public StatusHistory? StartHistory { get; set; }

    /// <summary>History row that broke the rule (e.g. the early release).</summary>
    public long? TriggerHistoryId { get; set; }
    public StatusHistory? TriggerHistory { get; set; }

    /// <summary>Rule-specific details as JSON (jsonb), e.g. expected vs actual dates.</summary>
    public string EvidenceJson { get; set; } = "{}";

    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
    public AnomalyWorkflowStatus WorkflowStatus { get; set; } = AnomalyWorkflowStatus.New;

    /// <summary>
    /// RuleId:InventoryNumberId:(TriggerHistoryId ?? StartHistoryId). Uses RuleId, not RuleVersionId,
    /// so editing a rule does not re-flag a problem that was already found.
    /// </summary>
    public string DeduplicationKey { get; set; } = string.Empty;

    /// <summary>Concurrency token mapped to PostgreSQL's xmin system column; not a real table column.</summary>
    public uint Version { get; set; }

    public ICollection<AnomalyNote> Notes { get; set; } = new List<AnomalyNote>();
    public ICollection<AnomalyStatusHistory> StatusChanges { get; set; } = new List<AnomalyStatusHistory>();
}