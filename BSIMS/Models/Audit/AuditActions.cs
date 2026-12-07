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

    // (for me) Add ImportFile, RunDetection, UpdateAnomalyStatus, UpdateRule,
    // CreateUser, DeactivateUser, ... as each feature is built.
    
    public const string ImportFile = "ImportFile";
    
    public const string RunDetection = "RunDetection";
}