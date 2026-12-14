using System.Diagnostics;
using System.Security.Claims;
using BSIMS.Models.Identity;
using BSIMS.Services.Users;
using BSIMS.ViewModels.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// User management (FR6). Admin only (NFR4): other roles get the Access denied page.
/// The add and edit forms are popups on the list page; a refused save shows the list again
/// with the same popup open and the reason inside it.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public sealed class UsersController(
    IUserService users,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<UsersController> logger) : Controller
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    /// <summary>All users with the add and edit popups.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index()
    {
        // Load time in the server log as evidence for NFR2 (the page shows no timings).
        var stopwatch = Stopwatch.StartNew();
        var list = await users.GetListAsync(CurrentUserId);
        stopwatch.Stop();

        logger.LogInformation("User list loaded in {ElapsedMs} ms ({Count} users)",
            stopwatch.ElapsedMilliseconds, list.Count);

        return View(new UsersPageViewModel { Users = list });
    }

    /// <summary>Creates an account. Success → back to the list (Post/Redirect/Get).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateInput input)
    {
        var result = await users.CreateAsync(input, CurrentUserId);

        if (result.Outcome == UserActionOutcome.Done)
        {
            TempData["Success"] = $"The account \"{result.UserName}\" was created. Give the user the temporary password in person.";
            return RedirectToAction(nameof(Index));
        }

        // Passwords are never sent back to the browser, so they must be typed again.
        input.Password = input.ConfirmPassword = null;
        return await ShowWithDialogAsync(UsersPageViewModel.CreateDialogId, result.Message, createInput: input);
    }

    /// <summary>Saves name, role and active.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditInput input)
    {
        var result = await users.UpdateAsync(id, input, CurrentUserId);

        switch (result.Outcome)
        {
            case UserActionOutcome.NotFound:
                return NotFound();

            case UserActionOutcome.Done:
                TempData["Success"] = $"The account \"{result.UserName}\" was saved.";
                return RedirectToAction(nameof(Index));

            case UserActionOutcome.NothingChanged:
                TempData["Warning"] = $"Nothing was changed for \"{result.UserName}\".";
                return RedirectToAction(nameof(Index));

            default: // Invalid
                return await ShowWithDialogAsync(UsersPageViewModel.EditDialogId(id), result.Message,
                    editedUserId: id, editInput: input);
        }
    }

    /// <summary>Sets a new temporary password and unlocks the account.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, PasswordResetInput input)
    {
        var result = await users.ResetPasswordAsync(id, input, CurrentUserId);

        switch (result.Outcome)
        {
            case UserActionOutcome.NotFound:
                return NotFound();

            case UserActionOutcome.Done:
                // The reset changes the security stamp; without a fresh cookie an admin who
                // reset their own password would be signed out at the next check.
                if (id == CurrentUserId && await userManager.GetUserAsync(User) is { } me)
                {
                    await signInManager.RefreshSignInAsync(me);
                }

                TempData["Success"] = $"The password of \"{result.UserName}\" was reset and the account is unlocked.";
                return RedirectToAction(nameof(Index));

            default: // Invalid
                return await ShowWithDialogAsync(UsersPageViewModel.EditDialogId(id), result.Message);
        }
    }

    /// <summary>The list page again with one popup open, its error and what the admin typed.</summary>
    private async Task<IActionResult> ShowWithDialogAsync(
        string dialogId,
        string? error,
        UserCreateInput? createInput = null,
        string? editedUserId = null,
        UserEditInput? editInput = null)
    {
        var model = new UsersPageViewModel
        {
            Users = await users.GetListAsync(CurrentUserId),
            CreateInput = createInput ?? new UserCreateInput(),
            EditedUserId = editedUserId,
            EditInput = editInput,
            OpenDialogId = dialogId,
            DialogError = error
        };

        return View(nameof(Index), model);
    }
}