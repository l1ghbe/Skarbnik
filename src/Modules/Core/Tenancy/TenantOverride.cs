namespace Skarbnik.Core.Tenancy;

/// <summary>
/// Scoped tenant for work without a signed-in user (background evaluation). A worker sets it right after creating
/// its DI scope; request handling never sets it, so the tenant still comes from the user there.
/// </summary>
public sealed class TenantOverride
{
    public Guid? TenantId { get; set; }
}
