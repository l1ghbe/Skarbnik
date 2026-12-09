using System.Globalization;
using Microsoft.AspNetCore.Http;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Identity.Infrastructure;

/// <summary>
/// The tenant of the signed-in user (SPEC §7.4). Reading tenant data without a signed-in user is a bug,
/// so it fails loudly instead of returning an empty tenant.
/// </summary>
internal sealed class ClaimsTenantContext(IHttpContextAccessor http) : ITenantContext
{
    public Guid TenantId =>
        http.HttpContext?.User.FindFirst(SkarbnikClaims.TenantId)?.Value is { } value
            ? Guid.Parse(value, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException("No signed-in user, so no tenant.");
}
