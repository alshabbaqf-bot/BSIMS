namespace BSIMS.ViewModels.Users;

/// <summary>Values posted by the "Add user" form. Checks are done in the user service.</summary>
/// <remarks>Nullable strings, so the service gives the message instead of an automatic "required" error.</remarks>
public sealed class UserCreateInput
{
    public string? FullName { get; set; }
    public string? UserName { get; set; }
    public string? Role { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}