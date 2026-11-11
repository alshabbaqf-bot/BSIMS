namespace BSIMS.Models.Identity;

/// <summary>
/// Custom claim types stored in the authentication cookie.
/// </summary>
public static class AppClaimTypes
{
    /// <summary>The user's display name (<see cref="ApplicationUser.FullName"/>).</summary>
    public const string FullName = "bsims:full_name";
}