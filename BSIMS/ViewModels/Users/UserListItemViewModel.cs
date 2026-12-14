namespace BSIMS.ViewModels.Users;

/// <summary>One row of the users page (and the values the edit popup starts with).</summary>
/// <param name="Role">The role name from <see cref="BSIMS.Models.Identity.RoleNames"/>.</param>
/// <param name="IsLockedOut">Too many wrong passwords; the lockout has not ended yet.</param>
/// <param name="IsCurrentUser">The signed-in admin's own row (some changes are blocked for it).</param>
public sealed record UserListItemViewModel(
    string Id,
    string FullName,
    string UserName,
    string Role,
    bool IsActive,
    bool IsLockedOut,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    string CreatedBy,
    bool IsCurrentUser);