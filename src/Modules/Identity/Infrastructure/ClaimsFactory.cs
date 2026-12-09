using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Security;
using Skarbnik.Identity.Domain;

namespace Skarbnik.Identity.Infrastructure;

/// <summary>Adds the tenant and display name to the sign-in cookie, next to the user id and roles.</summary>
internal sealed class ClaimsFactory(
    UserManager<SkarbnikUser> users, RoleManager<IdentityRole<Guid>> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<SkarbnikUser, IdentityRole<Guid>>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(SkarbnikUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(SkarbnikClaims.TenantId, user.TenantId.ToString("D", CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(SkarbnikClaims.DisplayName, user.DisplayName));
        return identity;
    }
}
