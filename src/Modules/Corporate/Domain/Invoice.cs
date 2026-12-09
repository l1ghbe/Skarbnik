using Skarbnik.Core.Tenancy;

namespace Skarbnik.Corporate.Domain;

/// <summary>
/// A receivable or payable invoice (SPEC §5.2).
/// Money is an integer amount in minor units (grosze, cents) plus its currency — never a float (SPEC §5.3).
/// </summary>
public sealed class Invoice : ITenantScoped
{
    private DateOnly? _paidDate;
    private InvoiceStatus _status;

    public required Guid Id { get; init; }
    public required Guid TenantId { get; init; }
    public required Guid CounterpartyId { get; init; }
    public required string Number { get; init; }
    public required InvoiceDirection Direction { get; init; }
    public required Currency Currency { get; init; }
    public required long AmountMinor { get; init; }
    public required DateOnly IssueDate { get; init; }
    public required DateOnly DueDate { get; init; }
    public DateOnly? PaidDate { get => _paidDate; init => _paidDate = value; }
    public required InvoiceStatus Status { get => _status; init => _status = value; }

    /// <summary>The whole amount was paid on <paramref name="date"/> (partial payments are not in the MVP, SPEC §6.1).</summary>
    public void MarkPaid(DateOnly date)
    {
        if (_status != InvoiceStatus.Open)
        {
            throw new InvalidOperationException($"Invoice {Number} is {_status}; only an open invoice can be paid.");
        }

        if (date < IssueDate)
        {
            throw new InvalidOperationException($"Invoice {Number} cannot be paid before it was issued.");
        }

        _status = InvoiceStatus.Paid;
        _paidDate = date;
    }
}
