using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <summary>Net exposure in one foreign currency and its PLN value at the rate shown to the user.</summary>
public sealed record FxExposureLine(
    Currency Currency,
    long OpenReceivablesMinor,
    long OpenPayablesMinor,
    long CashMinor,
    long NetMinor,
    decimal MidRate,
    string TableNo,
    DateOnly TableDate,
    long NetPlnMinor);

/// <summary>SPEC §6 "Net FX exposure (ccy)" = Σ open AR − Σ open AP + Σ cash, at the latest NBP table.</summary>
public static class FxExposure
{
    public static IReadOnlyList<FxExposureLine> Calculate(
        IEnumerable<Invoice> invoices, IEnumerable<BankBalance> balances, FxRateTable rates, DateOnly today)
    {
        var open = invoices.Where(i => i.Status == InvoiceStatus.Open).ToList();
        var cash = CashPosition.Current(balances, today);

        return [.. new[] { Currency.EUR, Currency.USD }.Select(currency =>
        {
            var ar = open.Where(i => i.Currency == currency && i.Direction == InvoiceDirection.AR).Sum(i => i.AmountMinor);
            var ap = open.Where(i => i.Currency == currency && i.Direction == InvoiceDirection.AP).Sum(i => i.AmountMinor);
            var cashMinor = cash.Where(b => b.Currency == currency).Sum(b => b.BalanceMinor);
            var net = ar - ap + cashMinor;
            var rate = rates.Require(currency.ToString(), today);
            return new FxExposureLine(
                currency, ar, ap, cashMinor, net, rate.MidRate, rate.TableNo, rate.EffectiveDate,
                MinorUnits.Round(net * rate.MidRate));
        })];
    }
}
