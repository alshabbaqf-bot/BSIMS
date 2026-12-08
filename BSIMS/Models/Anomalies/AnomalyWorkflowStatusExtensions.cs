namespace BSIMS.Models.Anomalies;

/// <summary>
/// Groups the workflow statuses into open and closed.
/// Open = New, Acknowledged, Investigating. Closed = Resolved, FalsePositive (the case is finished).
/// </summary>
public static class AnomalyWorkflowStatusExtensions
{
    public static bool IsOpen(this AnomalyWorkflowStatus status) =>
        status is not (AnomalyWorkflowStatus.Resolved or AnomalyWorkflowStatus.FalsePositive);

    // (for me) Used in memory only. Inside an EF query write the two statuses out,
    // because EF cannot translate a call to my own method into SQL.
}