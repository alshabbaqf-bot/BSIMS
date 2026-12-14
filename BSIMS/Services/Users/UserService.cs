using BSIMS.Data;
using BSIMS.Models.Audit;
using BSIMS.Models.Identity;
using BSIMS.Services.Audit;
using BSIMS.ViewModels.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Users;

/// <summary>
/// User management (FR6). Accounts are created by an admin and never deleted: a user who leaves
/// is deactivated, so their name stays on the anomalies, notes and audit entries they made.
/// Passwords go through Identity, so the same password rules and hashing apply as for sign-in.
/// </summary>
public sealed class UserService(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    IAuditService auditService) : IUserService
{
    /// <summary>Same limit as the database column Users.FullName.</summary>
    public const int MaxFullNameLength = 150;

    /// <summary>Same limit as Identity's UserName column.</summary>
    public const int MaxUserNameLength = 256;

    private const string UserEntityType = "User";

    public async Task<IReadOnlyList<UserListItemViewModel>> GetListAsync(string currentUserId)
    {
        // One role per user in this system; if a user ever had both, Admin is shown.
        var roleRows = await (
                from userRole in db.UserRoles
                join role in db.Roles on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync();

        var roleByUser = roleRows
            .GroupBy(r => r.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.Any(r => r.Name == RoleNames.Admin) ? RoleNames.Admin : g.First().Name ?? string.Empty);

        var users = await db.Users
            .AsNoTracking()
            .Select(u => new
            {
                u.Id, u.FullName, u.UserName, u.IsActive, u.LockoutEnd, u.LastLoginAt, u.CreatedAt,
                CreatedBy = u.CreatedByUser != null ? u.CreatedByUser.FullName : null
            })
            .ToListAsync();

        var now = DateTimeOffset.UtcNow;

        // (for me) Sorted in memory: the list is small and this keeps the query simple.
        return users
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.FullName)
            .Select(u => new UserListItemViewModel(
                u.Id,
                u.FullName,
                u.UserName ?? string.Empty,
                roleByUser.GetValueOrDefault(u.Id, string.Empty),
                u.IsActive,
                u.LockoutEnd > now,
                u.LastLoginAt,
                u.CreatedAt,
                u.CreatedBy ?? "System", // The first admin is created by the seeder, not by a person.
                u.Id == currentUserId))
            .ToList();
    }

    public async Task<UserActionResult> CreateAsync(UserCreateInput input, string adminId)
    {
        var fullName = input.FullName?.Trim() ?? string.Empty;
        var userName = input.UserName?.Trim() ?? string.Empty;

        if (CheckFullName(fullName) is { } nameError) return UserActionResult.Refused(nameError);
        if (userName.Length == 0) return UserActionResult.Refused("Enter a user name.");
        if (userName.Length > MaxUserNameLength)
            return UserActionResult.Refused($"The user name can have at most {MaxUserNameLength} characters.");
        if (!IsKnownRole(input.Role)) return UserActionResult.Refused("Choose a role.");
        if (CheckNewPassword(input.Password, input.ConfirmPassword) is { } passwordError)
            return UserActionResult.Refused(passwordError);

        var user = new ApplicationUser
        {
            UserName = userName,
            FullName = fullName,
            CreatedByUserId = adminId
        };

        // UserManager saves after each call, so the account and its role are wrapped in one
        // transaction: an account is never left without a role.
        await using var transaction = await db.Database.BeginTransactionAsync();

        // Identity checks the user name (allowed characters, not taken) and the password rules here.
        var created = await userManager.CreateAsync(user, input.Password!);
        if (!created.Succeeded) return UserActionResult.Refused(Describe(created));

        var roleAdded = await userManager.AddToRoleAsync(user, input.Role!);
        if (!roleAdded.Succeeded) return UserActionResult.Refused(Describe(roleAdded));

        await auditService.LogAsync(
            userId: adminId,
            action: AuditActions.CreateUser,
            outcome: AuditOutcome.Success,
            entityType: UserEntityType,
            entityId: user.Id,
            details: new { userName, fullName, role = input.Role });

        await transaction.CommitAsync();
        return new UserActionResult(UserActionOutcome.Done, UserName: userName);
    }

    public async Task<UserActionResult> UpdateAsync(string userId, UserEditInput input, string adminId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return new UserActionResult(UserActionOutcome.NotFound);

        var fullName = input.FullName?.Trim() ?? string.Empty;
        if (CheckFullName(fullName) is { } nameError) return UserActionResult.Refused(nameError);
        if (!IsKnownRole(input.Role)) return UserActionResult.Refused("Choose a role.");

        var currentRole = await GetRoleAsync(user);
        var nameChanged = fullName != user.FullName;
        var roleChanged = input.Role != currentRole;
        var activeChanged = input.IsActive != user.IsActive;

        if (!nameChanged && !roleChanged && !activeChanged)
        {
            return new UserActionResult(UserActionOutcome.NothingChanged, UserName: user.UserName);
        }

        // Guards so the system always keeps an admin who can sign in and manage users and rules.
        var losesAdminAccess = currentRole == RoleNames.Admin && user.IsActive
                               && (input.Role != RoleNames.Admin || !input.IsActive);
        if (losesAdminAccess)
        {
            if (user.Id == adminId)
            {
                return UserActionResult.Refused("You cannot deactivate your own account or remove your own Admin role.");
            }

            var admins = await userManager.GetUsersInRoleAsync(RoleNames.Admin);
            if (!admins.Any(a => a.IsActive && a.Id != user.Id))
            {
                return UserActionResult.Refused("At least one active admin is needed, so this change is not allowed.");
            }
        }

        // Only the changed values go into the audit entry.
        var changes = new Dictionary<string, object?>();
        if (nameChanged) changes["fullName"] = new { from = user.FullName, to = fullName };
        if (roleChanged) changes["role"] = new { from = currentRole, to = input.Role };
        if (activeChanged) changes["isActive"] = new { from = user.IsActive, to = input.IsActive };

        await using var transaction = await db.Database.BeginTransactionAsync();

        user.FullName = fullName;
        user.IsActive = input.IsActive;
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded) return UserActionResult.Refused(Describe(updated));

        if (roleChanged)
        {
            if (currentRole.Length > 0)
            {
                var removed = await userManager.RemoveFromRoleAsync(user, currentRole);
                if (!removed.Succeeded) return UserActionResult.Refused(Describe(removed));
            }

            var added = await userManager.AddToRoleAsync(user, input.Role!);
            if (!added.Succeeded) return UserActionResult.Refused(Describe(added));
        }

        // A new security stamp makes the user's current sign-in invalid at the next check
        // (every minute, set in Program.cs): a deactivated user is signed out and a user
        // whose role changed must sign in again to get the new menu and permissions.
        if (roleChanged || activeChanged)
        {
            await userManager.UpdateSecurityStampAsync(user);
        }

        await auditService.LogAsync(
            userId: adminId,
            action: AuditActions.UpdateUser,
            outcome: AuditOutcome.Success,
            entityType: UserEntityType,
            entityId: user.Id,
            details: new { userName = user.UserName, changes });

        await transaction.CommitAsync();
        return new UserActionResult(UserActionOutcome.Done, UserName: user.UserName);
    }

    public async Task<UserActionResult> ResetPasswordAsync(string userId, PasswordResetInput input, string adminId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return new UserActionResult(UserActionOutcome.NotFound);

        if (CheckNewPassword(input.NewPassword, input.ConfirmPassword) is { } passwordError)
            return UserActionResult.Refused(passwordError);

        // The reset token is created and used straight away: there is no email step,
        // the admin gives the user the new password in person.
        var token = await userManager.GeneratePasswordResetTokenAsync(user);

        await using var transaction = await db.Database.BeginTransactionAsync();

        // Checks the password rules, stores the new hash and changes the security stamp
        // (the user's open sessions end).
        var reset = await userManager.ResetPasswordAsync(user, token, input.NewPassword!);
        if (!reset.Succeeded) return UserActionResult.Refused(Describe(reset));

        // A forgotten password is the usual reason for a lockout, so the reset also unlocks.
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);

        // The password itself is never written to the log.
        await auditService.LogAsync(
            userId: adminId,
            action: AuditActions.ResetPassword,
            outcome: AuditOutcome.Success,
            entityType: UserEntityType,
            entityId: user.Id,
            details: new { userName = user.UserName });

        await transaction.CommitAsync();
        return new UserActionResult(UserActionOutcome.Done, UserName: user.UserName);
    }

    private async Task<string> GetRoleAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return roles.Contains(RoleNames.Admin) ? RoleNames.Admin : roles.FirstOrDefault() ?? string.Empty;
    }

    private static bool IsKnownRole(string? role) => role is not null && RoleNames.All.Contains(role);

    private static string? CheckFullName(string fullName) =>
        fullName.Length == 0 ? "Enter the full name."
        : fullName.Length > MaxFullNameLength ? $"The full name can have at most {MaxFullNameLength} characters."
        : null;

    /// <summary>Presence and match only; strength is checked by Identity's password rules.</summary>
    private static string? CheckNewPassword(string? password, string? confirm) =>
        string.IsNullOrEmpty(password) ? "Enter a temporary password."
        : password != confirm ? "The two passwords do not match."
        : null;

    /// <summary>Identity's own messages, e.g. "Username 'x' is already taken." or the missing password rules.</summary>
    private static string Describe(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(e => e.Description));
}