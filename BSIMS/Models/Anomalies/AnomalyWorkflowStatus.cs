namespace BSIMS.Models.Anomalies;

/// <summary>Investigation state of an anomaly (FR5).</summary>
public enum AnomalyWorkflowStatus
{
    New,
    Acknowledged,
    Investigating,
    Resolved,
    FalsePositive
}