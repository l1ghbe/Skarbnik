using System.Globalization;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Application.Calculations;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Api;

/// <summary>
/// The shapes clients see, built once for the REST endpoints and the live pushes (SPEC §7.3), so a pushed row or
/// KPI set is exactly what a reload would return.
/// </summary>
public static class CorporateViews
{
    public static DashboardResponse Dashboard(CorporateSnapshot snapshot, FxRateTable rates, DateOnly today)
    {
        var forecast = CashForecast.Calculate(snapshot.Invoices, snapshot.BankBalances, snapshot.RecurringOutflows, rates, today);
        var runway = Runway.Calculate(snapshot.Invoices, snapshot.BankBalances, snapshot.RecurringOutflows, rates, today);

        return new DashboardResponse(
            today,
            MoneyDto.Pln(runway.CashTodayPlnMinor),
            MoneyDto.Pln(forecast.MinimumPlnMinor),
            runway.Months?.ToString("0.00", CultureInfo.InvariantCulture),
            MoneyDto.Pln(Overdue.ReceivablesPlnMinor(snapshot.Invoices, rates, today)),
            [.. forecast.Weeks.Select(w => new ForecastWeekDto(
                w.Week, w.Start, w.End,
                MoneyDto.Pln(w.OpeningPlnMinor), MoneyDto.Pln(w.ReceiptsPlnMinor), MoneyDto.Pln(w.PayablesPlnMinor),
                MoneyDto.Pln(w.RecurringOutflowsPlnMinor), MoneyDto.Pln(w.ClosingPlnMinor)))]);
    }

    /// <summary>Net exposure per foreign currency (SPEC F3) and the rate each is valued with.</summary>
    public static IReadOnlyList<FxExposureRowDto> Exposure(CorporateSnapshot snapshot, FxRateTable rates, DateOnly today) =>
    [
        .. FxExposure.Calculate(snapshot.Invoices, snapshot.BankBalances, rates, today)
            .Select(l => new FxExposureRowDto(
                l.Currency,
                MoneyDto.Of(l.OpenReceivablesMinor, l.Currency),
                MoneyDto.Of(l.OpenPayablesMinor, l.Currency),
                MoneyDto.Of(l.CashMinor, l.Currency),
                MoneyDto.Of(l.NetMinor, l.Currency),
                l.MidRate.ToString(CultureInfo.InvariantCulture),
                l.TableNo,
                l.TableDate,
                MoneyDto.Pln(l.NetPlnMinor))),
    ];

    /// <summary>SPEC §6.1: open items at the latest table; closed ones at the table of their issue date.</summary>
    public static decimal PlnMinor(Invoice i, FxRateTable rates, DateOnly today) =>
        Pln.Minor(i.AmountMinor, i.Currency, rates, i.Status == InvoiceStatus.Open ? today : i.IssueDate);

    public static InvoiceRowDto Row(Invoice i, IReadOnlyDictionary<Guid, string> names, FxRateTable rates, DateOnly today) => new(
        i.Id, i.CounterpartyId, names.GetValueOrDefault(i.CounterpartyId, "?"), i.Number, i.Direction, i.Status,
        MoneyDto.Of(i.AmountMinor, i.Currency), MoneyDto.Pln(MinorUnits.Round(PlnMinor(i, rates, today))),
        i.IssueDate, i.DueDate, i.PaidDate, Overdue.DaysOverdue(i, today));
}
