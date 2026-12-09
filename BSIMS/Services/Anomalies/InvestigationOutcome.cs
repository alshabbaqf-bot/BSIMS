namespace BSIMS.Services.Anomalies;

/// <summary>Result of a status change or a new note; the controller turns it into a message.</summary>
public enum InvestigationOutcome
{
    Saved,
    NotFound,
    /// <summary>Not a forward move, or the anomaly is already closed.</summary>
    NotAllowed,
    ReasonRequired,
    Empty,
    TooLong,
    /// <summary>Someone else changed the anomaly after the page was opened.</summary>
    Conflict
}