namespace BSIMS.Models.Audit;

/// <summary>
/// Action names stored in <see cref="AuditLog.Action"/>.
/// Using constants instead of free text keeps values consistent,
/// so the audit log can be filtered reliably.
/// </summary>
public static class AuditActions
{
    /// <summary>A sign-in attempt (successful or failed).</summary>
    public const string Login = "Login";

    /// <summary>A user signed out.</summary>
    public const string Logout = "Logout";
    
    public const string ImportFile = "ImportFile";
    
    public const string RunDetection = "RunDetection";
    
    /// <summary>A user changed an anomaly's workflow status.</summary>
    public const string UpdateAnomalyStatus = "UpdateAnomalyStatus";

    /// <summary>A user added an investigation note to an anomaly.</summary>
    public const string AddAnomalyNote = "AddAnomalyNote";
    
    /// <summary>A user downloaded the anomaly list as a file.</summary>
    public const string ExportAnomalies = "ExportAnomalies";
    
    /// <summary>An admin changed a detection rule (severity, settings or active).</summary>
    public const string UpdateRule = "UpdateRule";
    
    /// <summary>An admin created a user account.</summary>
    public const string CreateUser = "CreateUser";

    /// <summary>An admin changed a user's name, role or active status.</summary>
    public const string UpdateUser = "UpdateUser";

    /// <summary>An admin set a new temporary password for a user (the password is not logged).</summary>
    public const string ResetPassword = "ResetPassword";
}