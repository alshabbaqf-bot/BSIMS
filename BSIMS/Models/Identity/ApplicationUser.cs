using Microsoft.AspNetCore.Identity;

namespace BSIMS.Models.Identity;

/// <summary>
/// Application user. Extends IdentityUser with BSIMS-specific profile and audit columns.
/// </summary>
public class ApplicationUser :  IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Admin who created this account. Null for the seeded Admin.</summary>
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }
}