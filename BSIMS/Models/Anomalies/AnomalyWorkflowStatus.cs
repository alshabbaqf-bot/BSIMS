namespace BSIMS.Models.Anomalies;

/// <summary>Investigation state of an anomaly.</summary>
public enum AnomalyWorkflowStatus
{
    New,
    Acknowledged,
    Investigating,
    Resolved,
    FalsePositive
}