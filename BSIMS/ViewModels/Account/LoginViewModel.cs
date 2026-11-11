using System.ComponentModel.DataAnnotations;

namespace BSIMS.ViewModels.Account;

/// <summary>
/// Data posted by the login form.
/// </summary>
public class LoginViewModel
{
    /// <summary>The user's login name.</summary>
    [Required(ErrorMessage = "Enter your username.")]
    [StringLength(256)]
    [Display(Name = "Username")]
    public string UserName { get; set; } = string.Empty;

    /// <summary>The user's password. Never echoed back to the page.</summary>
    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Page the user tried to open before being sent to login.</summary>
    public string? ReturnUrl { get; set; }
}