namespace BSIMS.ViewModels.Users;

/// <summary>Values posted by the "Reset password" form.</summary>
public sealed class PasswordResetInput
{
    public string? NewPassword { get; set; }
    public string? ConfirmPassword { get; set; }
}