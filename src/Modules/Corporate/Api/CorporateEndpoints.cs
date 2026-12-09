using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Core.Security;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Application.Calculations;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Api;

/// <summary>Read endpoints of the Corporate module (SPEC §9). Every one requires <see cref="Policies.RiskRead"/>.</summary>
public static class CorporateEndpoints
{
    public const int DefaultPageSize = 100;
    public const int MaxPageSize = 1000;

    public static IEndpointRouteBuilder MapCorporateEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization(Policies.RiskRead).WithTags("Corporate");

        api.MapGet("/dashboard", GetDashboard).WithName("GetDashboard")
            .WithSummary("KPIs and the 13-week cash forecast, in PLN.");
        api.MapGet("/invoices", GetInvoices).WithName("GetInvoices")
            .WithSummary("Receivables and payables, paged, with totals over the whole filtered set.");
        api.MapGet("/fx/exposure", GetFxExposure).WithName("GetFxExposure")
            .WithSummary("Net exposure per foreign currency and the NBP table it is valued with.");
        return app;
    }

    internal static async Task<Ok<DashboardResponse>> GetDashboard(
        ICorporateReadModel data, IFxRateTableProvider fx, IBusinessClock clock, CancellationToken ct)
    {
        var (snapshot, rates, today) = (await data.LoadAsync(ct), await fx.GetAsync(ct), clock.Today);

        var forecast = CashForecast.Calculate(snapshot.Invoices, snapshot.BankBalances, snapshot.RecurringOutflows, rates, today);
        var runway = Runway.Calculate(snapshot.Invoices, snapshot.BankBalances, snapshot.RecurringOutflows, rates, today);

        return TypedResults.Ok(new DashboardResponse(
            today,
            MoneyDto.Pln(runway.CashTodayPlnMinor),
            MoneyDto.Pln(forecast.MinimumPlnMinor),
            runway.Months?.ToString("0.00", CultureInfo.InvariantCulture),
            MoneyDto.Pln(Overdue.ReceivablesPlnMinor(snapshot.Invoices, rates, today)),
            [.. forecast.Weeks.Select(w => new ForecastWeekDto(
                w.Week, w.Start, w.End,
                MoneyDto.Pln(w.OpeningPlnMinor), MoneyDto.Pln(w.ReceiptsPlnMinor), MoneyDto.Pln(w.PayablesPlnMinor),
                MoneyDto.Pln(w.RecurringOutflowsPlnMinor), MoneyDto.Pln(w.ClosingPlnMinor)))]));
    }

    /// <param name="status">Open, Paid or Cancelled.</param>
    /// <param name="direction">AR (receivables) or AP (payables).</param>
    /// <param name="currency">PLN, EUR or USD.</param>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Rows per page, 1–1000 (default 100).</param>
    internal static async Task<Results<Ok<InvoicePageDto>, ValidationProblem>> GetInvoices(
        ICorporateReadModel data, IFxRateTableProvider fx, IBusinessClock clock, CancellationToken ct,
        string? status = null, string? direction = null, string? currency = null, int page = 1, int pageSize = DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var statusFilter = ParseEnum<InvoiceStatus>(status, nameof(status), errors);
        var directionFilter = ParseEnum<InvoiceDirection>(direction, nameof(direction), errors);
        var currencyFilter = ParseEnum<Currency>(currency, nameof(currency), errors);
        if (page < 1)
        {
            errors[nameof(page)] = ["Must be 1 or greater."];
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors[nameof(pageSize)] = [$"Must be between 1 and {MaxPageSize}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var (snapshot, rates, today) = (await data.LoadAsync(ct), await fx.GetAsync(ct), clock.Today);
        var names = snapshot.Counterparties.ToDictionary(c => c.Id, c => c.Name);

        var filtered = snapshot.Invoices
            .Where(i => statusFilter is null || i.Status == statusFilter)
            .Where(i => directionFilter is null || i.Direction == directionFilter)
            .Where(i => currencyFilter is null || i.Currency == currencyFilter)
            .OrderByDescending(i => i.IssueDate)
            .ThenBy(i => i.Number, StringComparer.Ordinal)
            .ToList();

        // SPEC §6.1: open items at the latest table; closed ones at the table of their issue date.
        decimal PlnMinor(Invoice i) => Pln.Minor(i.AmountMinor, i.Currency, rates, i.Status == InvoiceStatus.Open ? today : i.IssueDate);

        var notCancelled = filtered.Where(i => i.Status != InvoiceStatus.Cancelled).ToList();
        var overdue = filtered.Where(i => Overdue.IsOverdue(i, today)).ToList();
        var totals = new InvoiceTotalsDto(
            filtered.Count,
            MoneyDto.Pln(MinorUnits.Round(notCancelled.Where(i => i.Direction == InvoiceDirection.AR).Sum(PlnMinor))),
            MoneyDto.Pln(MinorUnits.Round(notCancelled.Where(i => i.Direction == InvoiceDirection.AP).Sum(PlnMinor))),
            overdue.Count,
            MoneyDto.Pln(MinorUnits.Round(overdue.Where(i => i.Direction == InvoiceDirection.AR).Sum(PlnMinor))));

        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new InvoiceRowDto(
                i.Id, i.CounterpartyId, names.GetValueOrDefault(i.CounterpartyId, "?"), i.Number, i.Direction, i.Status,
                MoneyDto.Of(i.AmountMinor, i.Currency), MoneyDto.Pln(MinorUnits.Round(PlnMinor(i))),
                i.IssueDate, i.DueDate, i.PaidDate, Overdue.DaysOverdue(i, today)))
            .ToList();

        return TypedResults.Ok(new InvoicePageDto(items, page, pageSize, filtered.Count, totals));
    }

    internal static async Task<Ok<FxExposureResponse>> GetFxExposure(
        ICorporateReadModel data, IFxRateTableProvider fx, IBusinessClock clock, CancellationToken ct)
    {
        var (snapshot, rates, today) = (await data.LoadAsync(ct), await fx.GetAsync(ct), clock.Today);

        var rows = FxExposure.Calculate(snapshot.Invoices, snapshot.BankBalances, rates, today)
            .Select(l => new FxExposureRowDto(
                l.Currency,
                MoneyDto.Of(l.OpenReceivablesMinor, l.Currency),
                MoneyDto.Of(l.OpenPayablesMinor, l.Currency),
                MoneyDto.Of(l.CashMinor, l.Currency),
                MoneyDto.Of(l.NetMinor, l.Currency),
                l.MidRate.ToString(CultureInfo.InvariantCulture),
                l.TableNo,
                l.TableDate,
                MoneyDto.Pln(l.NetPlnMinor)))
            .ToList();

        return TypedResults.Ok(new FxExposureResponse(today, rows));
    }

    /// <summary>Accepts only the enum's names (case-insensitive) — never numbers like "1" (SPEC §11 input validation).</summary>
    private static T? ParseEnum<T>(string? value, string name, Dictionary<string, string[]> errors)
        where T : struct, Enum
    {
        if (value is null)
        {
            return null;
        }

        var match = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, value, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            errors[name] = [$"Must be one of: {string.Join(", ", Enum.GetNames<T>())}."];
            return null;
        }

        return Enum.Parse<T>(match);
    }
}
