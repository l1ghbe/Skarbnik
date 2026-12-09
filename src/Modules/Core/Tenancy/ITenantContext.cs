namespace Skarbnik.Core.Tenancy;

/// <summary>The tenant the current request or job works for.</summary>
public interface ITenantContext
{
    Guid TenantId { get; }
}

/// <summary>Tenant context with a fixed tenant, used while the MVP has a single tenant.</summary>
public sealed class FixedTenantContext(Guid tenantId) : ITenantContext
{
    public Guid TenantId { get; } = tenantId;
}

/// <summary>Well-known tenants.</summary>
public static class Tenants
{
    /// <summary>The single demo tenant of the MVP.</summary>
    public static readonly Guid Demo = new("0193a6f0-0000-7000-8000-000000000001");

    /// <summary>Tenants background jobs work for. The MVP has one (SPEC §7.4).</summary>
    public static readonly IReadOnlyList<Guid> All = [Demo];
}
