namespace BSIMS.Services.Users;

/// <summary>What happened when an admin created, changed or reset a user; the controller turns it into a message.</summary>
public enum UserActionOutcome
{
    Done,
    NotFound,
    /// <summary>The form had the same values as the saved account.</summary>
    NothingChanged,
    /// <summary>A check failed (missing value, taken user name, weak password, blocked change); see the message.</summary>
    Invalid
}

/// <summary>Outcome of a user action.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="Message">Why it was refused (only for <see cref="UserActionOutcome.Invalid"/>).</param>
/// <param name="UserName">The account's user name, for the success message.</param>
public sealed record UserActionResult(
    UserActionOutcome Outcome,
    string? Message = null,
    string? UserName = null)
{
    public static UserActionResult Refused(string message) => new(UserActionOutcome.Invalid, message);
}