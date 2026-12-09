using Microsoft.AspNetCore.Identity;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Identity.Domain;

/// <summary>
/// A person who signs in. The user is where the tenant comes from (SPEC §7.4), so users are looked up
/// <em>before</em> a tenant is known and carry no tenant query filter (documented exception, AGENTS §2).
/// </summary>
public sealed class SkarbnikUser : IdentityUser<Guid>, ITenantScoped
{
    public Guid TenantId { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>Public demo account: has no password, signs in only through the demo endpoint, always Viewer.</summary>
    public bool IsDemo { get; set; }
}
