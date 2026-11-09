using BSIMS.Models.Identity;
using BSIMS.Models.Import;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.Models.Rules;

/// <summary>One execution of the detection engine and its results.</summary>
public class DetectionRun
{
    public long Id { get; set; }
    public DetectionTriggerType TriggerType { get; set; }

    /// <summary>Batch that triggered the run. Null for manual runs.</summary>
    public long? ImportBatchId { get; set; }
    public ImportBatch? ImportBatch { get; set; }

    public string StartedByUserId { get; set; } = string.Empty;
    public ApplicationUser StartedByUser { get; set; } = null!;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public DetectionRunStatus RunStatus { get; set; } = DetectionRunStatus.Running;

    public int NumbersEvaluated { get; set; }
    public int NewAnomalies { get; set; }

    /// <summary>Anomalies found again but skipped because their DeduplicationKey already exists.</summary>
    public int ExistingAnomalies { get; set; }

    public string? ErrorMessage { get; set; }
}