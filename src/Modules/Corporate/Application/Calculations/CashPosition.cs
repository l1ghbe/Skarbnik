using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <summary>Cash today: the newest balance of each account (as of today or earlier).</summary>
public static class CashPosition
{
    public static IReadOnlyList<BankBalance> Current(IEnumerable<BankBalance> balances, DateOnly today) =>
        balances
            .Where(b => b.AsOf <= today)
            .GroupBy(b => b.AccountId, StringComparer.Ordinal)
            .Select(g => g.MaxBy(b => b.AsOf)!)
            .ToList();

    /// <summary>Total cash in PLN at the latest rates (open items and cash use the latest table, SPEC §6.1).</summary>
    public static long TodayPlnMinor(IEnumerable<BankBalance> balances, FxRateTable rates, DateOnly today) =>
        MinorUnits.Round(Current(balances, today).Sum(b => Pln.Minor(b.BalanceMinor, b.Currency, rates, today)));
}
