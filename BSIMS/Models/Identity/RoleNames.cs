namespace BSIMS.Models.Identity;

/// <summary>Role names used for seeding and [Authorize(Roles = ...)] checks.</summary>
public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Supervisor = "Supervisor";
    public const string BssUser = "BSSUser";

    public static readonly string[] All = [Admin, Supervisor, BssUser];
}