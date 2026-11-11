using System.Security.Claims;
using BSIMS.Models.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace BSIMS.Services.Identity;

/// <summary>
/// Builds the signed-in user's claims, adding the full name to Identity's default claims
/// (user id, username and roles).
/// </summary>
/// <remarks>
/// The claims are stored in the authentication cookie, so pages can show the name without
/// a database query on every request. A changed name appears after the user's next sign-in.
/// </remarks>
public class AppUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    /// <inheritdoc />
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (!string.IsNullOrWhiteSpace(user.FullName))
        {
            identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));
        }

        return identity;
    }
}