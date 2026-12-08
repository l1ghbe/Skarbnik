using Skarbnik.Core.Tenancy;

namespace Skarbnik.Corporate.Domain;

/// <summary>A customer or supplier (SPEC §5.2).</summary>
public sealed class Counterparty : ITenantScoped
{
    public required Guid Id { get; init; }
    public required Guid TenantId { get; init; }
    public required string Name { get; init; }
    public required CounterpartyType Type { get; init; }
}
