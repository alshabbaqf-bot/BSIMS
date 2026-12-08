using BSIMS.Models.Audit;
using BSIMS.Models.Identity;
using BSIMS.Services.Audit;
using BSIMS.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// Handles sign-in, sign-out and the access-denied page.
/// </summary>
/// <remarks>
/// <see cref="AllowAnonymousAttribute"/> is placed on individual actions, not on the class,
/// so any action added here later is protected by default.
/// </remarks>
public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IAuditService auditService) : Controller
{
    private const string UserEntityType = "User";

    // One message for unknown, inactive and wrong-password cases,
    // so the page does not reveal which usernames exist.
    private const string InvalidLoginMessage = "Invalid username or password.";

    private const string LockedOutMessage =
        "This account is temporarily locked after too many failed attempts. Try again in 15 minutes.";

    /// <summary>Reasons recorded in the audit details of a failed login.</summary>
    private static class LoginFailureReason
    {
        public const string UnknownUser = "UnknownUser";
        public const string Inactive = "Inactive";
        public const string WrongPassword = "WrongPassword";
        public const string LockedOut = "LockedOut";
    }

    /// <summary>Shows the login form.</summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        // Already signed in: skip the form.
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    /// <summary>Validates the credentials and signs the user in.</summary>
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userName = model.UserName.Trim();
        var user = await userManager.FindByNameAsync(userName);

        if (user is null)
        {
            await LogLoginFailureAsync(null, userName, LoginFailureReason.UnknownUser);
            return InvalidLogin(model);
        }

        // Deactivated accounts are rejected before the password check.
        if (!user.IsActive)
        {
            await LogLoginFailureAsync(user.Id, userName, LoginFailureReason.Inactive);
            return InvalidLogin(model);
        }

        // lockoutOnFailure: counts failures and locks the account (5 attempts / 15 min, set in Program.cs).
        var result = await signInManager.PasswordSignInAsync(
            user, model.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            user.LastLoginAt = DateTime.UtcNow;
            await userManager.UpdateAsync(user);

            await auditService.LogAsync(
                user.Id, AuditActions.Login, AuditOutcome.Success, UserEntityType, user.Id);

            return RedirectToLocal(model.ReturnUrl);
        }

        if (result.IsLockedOut)
        {
            await LogLoginFailureAsync(user.Id, userName, LoginFailureReason.LockedOut);
            ModelState.AddModelError(string.Empty, LockedOutMessage);
            return View(model);
        }

        await LogLoginFailureAsync(user.Id, userName, LoginFailureReason.WrongPassword);
        return InvalidLogin(model);
    }

    /// <summary>Signs the current user out.</summary>
    /// <remarks>POST with an anti-forgery token, so another site cannot sign the user out (CSRF).</remarks>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        // Read the id before signing out; afterward the request no longer has a user.
        var userId = userManager.GetUserId(User);

        await signInManager.SignOutAsync();
        await auditService.LogAsync(
            userId, AuditActions.Logout, AuditOutcome.Success, UserEntityType, userId);

        return RedirectToAction(nameof(Login));
    }

    /// <summary>Shown when a signed-in user opens a page their role does not allow.</summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    /// <summary>Adds the generic error and redisplay the form.</summary>
    private IActionResult InvalidLogin(LoginViewModel model)
    {
        ModelState.AddModelError(string.Empty, InvalidLoginMessage);
        return View(model);
    }

    /// <summary>Writes a failed-login audit entry with the attempted username and the reason.</summary>
    private Task LogLoginFailureAsync(string? userId, string attemptedUserName, string reason) =>
        auditService.LogAsync(
            userId,
            AuditActions.Login,
            AuditOutcome.Failure,
            UserEntityType,
            userId,
            new { attemptedUserName, reason });

    /// <summary>
    /// Redirects to <paramref name="returnUrl"/> only if it points inside this site;
    /// otherwise goes to the home page. Prevents open-redirect attacks.
    /// </summary>
    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(DashboardController.Index), "Dashboard");
}