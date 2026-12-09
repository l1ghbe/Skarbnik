using Skarbnik.Core.Tenancy;

namespace Skarbnik.Corporate.Domain;

/// <summary>Balance of one bank account on one business date (SPEC §5.2).</summary>
public sealed class BankBalance : ITenantScoped
{
    private long _balanceMinor;

    public required Guid Id { get; init; }
    public required Guid TenantId { get; init; }
    public required string AccountId { get; init; }
    public required Currency Currency { get; init; }
    public required long BalanceMinor { get => _balanceMinor; init => _balanceMinor = value; }
    public required DateOnly AsOf { get; init; }

    /// <summary>Money in (positive) or out (negative) on the balance date.</summary>
    public void Post(long amountMinor) => _balanceMinor = checked(_balanceMinor + amountMinor);
}
