namespace BSIMS.Services.Rules;

/// <summary>What happened when an admin saved a rule; the controller turns it into a message.</summary>
public enum RuleSaveOutcome
{
    Saved,
    NotFound,
    /// <summary>The form had the same values as the current version.</summary>
    NothingChanged,
    /// <summary>The settings or the reason failed a check; see the error message.</summary>
    Invalid,
    /// <summary>Someone saved a newer version after the page was opened.</summary>
    Conflict
}

/// <summary>Outcome of a rule save.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="ErrorMessage">Why the save was refused (only for <see cref="RuleSaveOutcome.Invalid"/>).</param>
/// <param name="VersionNumber">The rule's current version after the save.</param>
/// <param name="NewVersionCreated">True when severity or settings changed (a new version was added).</param>
public sealed record RuleSaveResult(
    RuleSaveOutcome Outcome,
    string? ErrorMessage = null,
    int VersionNumber = 0,
    bool NewVersionCreated = false);