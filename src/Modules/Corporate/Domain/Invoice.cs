using Skarbnik.Core.Tenancy;

namespace Skarbnik.Corporate.Domain;

/// <summary>
/// A receivable or payable invoice (SPEC §5.2).
/// Money is an integer amount in minor units (grosze, cents) plus its currency — never a float (SPEC §5.3).
/// </summary>
public sealed class Invoice : ITenantScoped
{
    public required Guid Id { get; init; }
    public required Guid TenantId { get; init; }
    public required Guid CounterpartyId { get; init; }
    public required string Number { get; init; }
    public required InvoiceDirection Direction { get; init; }
    public required Currency Currency { get; init; }
    public required long AmountMinor { get; init; }
    public required DateOnly IssueDate { get; init; }
    public required DateOnly DueDate { get; init; }
    public DateOnly? PaidDate { get; init; }
    public required InvoiceStatus Status { get; init; }
}
