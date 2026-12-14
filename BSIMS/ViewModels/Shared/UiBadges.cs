using BSIMS.Models.Anomalies;
using BSIMS.Models.Identity;
using BSIMS.Models.Import;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Shared;

/// <summary>
/// Badge color (CSS class from site.css) and display text for the enums that appear on
/// several pages, so the same value always looks the same everywhere.
/// </summary>
public static class UiBadges
{
    /// <summary>High = red, Medium = amber, Low = gray.</summary>
    public static string Css(Severity severity) => severity switch
    {
        Severity.High => "ui-badge-red",
        Severity.Medium => "ui-badge-amber",
        _ => "ui-badge-grey"
    };

    /// <summary>New = blue, in progress = amber, Resolved = green, False positive = gray.</summary>
    public static string Css(AnomalyWorkflowStatus status) => status switch
    {
        AnomalyWorkflowStatus.New => "ui-badge-blue",
        AnomalyWorkflowStatus.Acknowledged or AnomalyWorkflowStatus.Investigating => "ui-badge-amber",
        AnomalyWorkflowStatus.Resolved => "ui-badge-green",
        _ => "ui-badge-grey"
    };

    public static string Css(ImportStatus status) => status switch
    {
        ImportStatus.Completed => "ui-badge-green",
        ImportStatus.CompletedWithErrors => "ui-badge-amber",
        ImportStatus.Failed => "ui-badge-red",
        _ => "ui-badge-blue" // Processing
    };

    public static string Css(DetectionRunStatus status) => status switch
    {
        DetectionRunStatus.Completed => "ui-badge-green",
        DetectionRunStatus.Failed => "ui-badge-red",
        _ => "ui-badge-blue" // Running
    };

    /// <summary>Readable text for a workflow status ("False positive" instead of "FalsePositive").</summary>
    public static string Label(AnomalyWorkflowStatus status) =>
        status == AnomalyWorkflowStatus.FalsePositive ? "False positive" : status.ToString();

    /// <summary>Short text for an import status, sized for a badge.</summary>
    public static string Label(ImportStatus status) =>
        status == ImportStatus.CompletedWithErrors ? "With errors" : status.ToString();
    
    
    /// <summary>Admin = blue, BSS User = gray.</summary>
    public static string RoleCss(string role) => role == RoleNames.Admin ? "ui-badge-blue" : "ui-badge-grey";

    /// <summary>Readable role name ("BSS User" instead of the stored "BSSUser").</summary>
    public static string RoleLabel(string role) => role == RoleNames.BssUser ? "BSS User" : role;
}