namespace BSIMS.ViewModels.Users;

/// <summary>Values posted by the edit form. The user name cannot be changed after creation.</summary>
public sealed class UserEditInput
{
    public string? FullName { get; set; }
    public string? Role { get; set; }
    public bool IsActive { get; set; }
}