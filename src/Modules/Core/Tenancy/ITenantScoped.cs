namespace Skarbnik.Core.Tenancy;

/// <summary>
/// Every aggregate carries the tenant it belongs to (AGENTS.md §2, SPEC §7.4).
/// The MVP has one tenant; the global query filter keeps multi-tenancy possible later.
/// </summary>
public interface ITenantScoped
{
    Guid TenantId { get; }
}
