using BSIMS.ViewModels.Users;

namespace BSIMS.Services.Users;

/// <summary>Lists and manages user accounts (Admin only). Every change is audited.</summary>
public interface IUserService
{
    /// <summary>All users, active first, then by name. <paramref name="currentUserId"/> marks the admin's own row.</summary>
    Task<IReadOnlyList<UserListItemViewModel>> GetListAsync(string currentUserId);

    /// <summary>Creates an account with a role and a temporary password.</summary>
    Task<UserActionResult> CreateAsync(UserCreateInput input, string adminId);

    /// <summary>
    /// Changes name, role and active. A role or active change signs the user out
    /// (new security stamp). An admin cannot deactivate or demote themselves or the last active admin.
    /// </summary>
    Task<UserActionResult> UpdateAsync(string userId, UserEditInput input, string adminId);

    /// <summary>Sets a new temporary password and unlocks the account.</summary>
    Task<UserActionResult> ResetPasswordAsync(string userId, PasswordResetInput input, string adminId);
}