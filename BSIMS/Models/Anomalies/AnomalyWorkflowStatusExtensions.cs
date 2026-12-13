namespace BSIMS.Models.Anomalies;

/// <summary>
/// Groups the workflow statuses into open and closed.
/// Open = New, Acknowledged, Investigating. Closed = Resolved, FalsePositive (the case is finished).
/// </summary>
public static class AnomalyWorkflowStatusExtensions
{
    public static bool IsOpen(this AnomalyWorkflowStatus status) =>
        status is not (AnomalyWorkflowStatus.Resolved or AnomalyWorkflowStatus.FalsePositive);
    
    /// <summary>
    /// Statuses this status may move to: only forward, steps may be skipped
    /// (e.g. New → Resolved for an obvious case). Closed statuses are final.
    /// </summary>
    public static IReadOnlyList<AnomalyWorkflowStatus> NextStatuses(this AnomalyWorkflowStatus status) => status switch
    {
        AnomalyWorkflowStatus.New =>
        [AnomalyWorkflowStatus.Acknowledged, AnomalyWorkflowStatus.Investigating,
            AnomalyWorkflowStatus.Resolved, AnomalyWorkflowStatus.FalsePositive],
        AnomalyWorkflowStatus.Acknowledged =>
            [AnomalyWorkflowStatus.Investigating, AnomalyWorkflowStatus.Resolved, AnomalyWorkflowStatus.FalsePositive],
        AnomalyWorkflowStatus.Investigating =>
            [AnomalyWorkflowStatus.Resolved, AnomalyWorkflowStatus.FalsePositive],
        _ => []
    };

    public static bool CanMoveTo(this AnomalyWorkflowStatus from, AnomalyWorkflowStatus to) =>
        from.NextStatuses().Contains(to);

    /// <summary>Closing an anomaly (Resolved / False positive) needs a reason, so the decision can be checked later.</summary>
    public static bool RequiresReason(this AnomalyWorkflowStatus status) => !status.IsOpen();
}