using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Api;

/// <summary>
/// Money on the wire: a decimal string with two places plus its ISO 4217 code (SPEC §5.3).
/// The frontend formats it; it never calculates with it.
/// </summary>
public sealed record MoneyDto(string Amount, Currency Currency)
{
    public static MoneyDto Pln(long minor) => new(MinorUnits.Format(minor), Currency.PLN);

    public static MoneyDto Of(long minor, Currency currency) => new(MinorUnits.Format(minor), currency);
}

public sealed record DashboardResponse(
    DateOnly AsOf,
    MoneyDto CashToday,
    MoneyDto MinimumForecastCash,
    /// <summary>Months of cash left as a decimal string; null means unlimited (net inflow).</summary>
    string? RunwayMonths,
    MoneyDto OverdueReceivables,
    IReadOnlyList<ForecastWeekDto> Forecast);

public sealed record ForecastWeekDto(
    int Week,
    DateOnly Start,
    DateOnly End,
    MoneyDto Opening,
    MoneyDto Receipts,
    MoneyDto Payables,
    MoneyDto RecurringOutflows,
    MoneyDto Closing);

public sealed record InvoiceRowDto(
    Guid Id,
    Guid CounterpartyId,
    string CounterpartyName,
    string Number,
    InvoiceDirection Direction,
    InvoiceStatus Status,
    MoneyDto Amount,
    MoneyDto AmountPln,
    DateOnly IssueDate,
    DateOnly DueDate,
    DateOnly? PaidDate,
    int DaysOverdue);

/// <summary>Totals over the whole filtered set, not just the page (SPEC F2 pinned totals row).</summary>
public sealed record InvoiceTotalsDto(
    int Count,
    MoneyDto Receivables,
    MoneyDto Payables,
    int OverdueCount,
    MoneyDto OverdueReceivables);

public sealed record InvoicePageDto(
    IReadOnlyList<InvoiceRowDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    InvoiceTotalsDto Totals);

public sealed record FxExposureResponse(DateOnly AsOf, IReadOnlyList<FxExposureRowDto> Rows);

public sealed record FxExposureRowDto(
    Currency Currency,
    MoneyDto OpenReceivables,
    MoneyDto OpenPayables,
    MoneyDto Cash,
    MoneyDto Net,
    /// <summary>NBP mid rate, PLN per unit, as published (e.g. "4.4382").</summary>
    string MidRate,
    string TableNo,
    DateOnly TableDate,
    MoneyDto NetPln);
