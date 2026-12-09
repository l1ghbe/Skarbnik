using System.Globalization;
using Microsoft.AspNetCore.Http;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Identity.Infrastructure;

/// <summary>
/// The tenant of the signed-in user (SPEC §7.4), or the one a background job set on <see cref="TenantOverride"/>.
/// Reading tenant data with neither is a bug, so it fails loudly instead of returning an empty tenant.
/// </summary>
internal sealed class ClaimsTenantContext(IHttpContextAccessor http, TenantOverride background) : ITenantContext
{
    public Guid TenantId =>
        background.TenantId ?? (http.HttpContext?.User.FindFirst(SkarbnikClaims.TenantId)?.Value is { } value
            ? Guid.Parse(value, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException("No signed-in user, so no tenant."));
}
