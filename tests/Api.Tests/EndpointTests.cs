using System.Net;
using System.Text.Json;
using Xunit;

namespace Skarbnik.Api.Tests;

/// <summary>
/// SPEC §16 step 1.4: responses match the hand-computed values. Rates: EUR 4.4382 (latest), so
/// 100.00 EUR cash = 443.82 PLN and the 50.00 EUR receivable = 221.91 PLN.
/// </summary>
public sealed class EndpointTests(TestApi api) : IClassFixture<TestApi>
{
    private async Task<JsonElement> GetJson(string url)
    {
        using var session = await api.DemoAsync(); // read endpoints: the read-only demo Viewer is enough
        using var response = await session.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
    }

    private static string Amount(JsonElement money) => money.GetProperty("amount").GetString()!;

    [Fact]
    public async Task Dashboard_returns_KPIs_and_forecast_as_hand_computed()
    {
        var json = await GetJson("/api/v1/dashboard");

        Assert.Equal("2026-12-09", json.GetProperty("asOf").GetString());
        // 10 000.00 PLN + 100.00 EUR × 4.4382 = 10 443.82
        Assert.Equal("10443.82", Amount(json.GetProperty("cashToday")));
        Assert.Equal("PLN", json.GetProperty("cashToday").GetProperty("currency").GetString());
        // Overdue receivables: 500.00 + 200.00
        Assert.Equal("700.00", Amount(json.GetProperty("overdueReceivables")));
        // Runway: inflows 3.00; outflows in (09-09, 12-09]: payroll 3 × 5 000 + ZUS 3 × 100 + rent 3 × 2 000 = 21 300.00
        // (21 300.00 − 3.00) / 3 = 7 099.00 per month; 10 443.82 / 7 099.00 = 1.471… → "1.47"
        Assert.Equal("1.47", json.GetProperty("runwayMonths").GetString());

        var weeks = json.GetProperty("forecast").EnumerateArray().ToList();
        Assert.Equal(13, weeks.Count);
        // W1: 10 443.82 + 221.91 − 300.00 − 5 000.00 = 5 365.73; W2 +1 000; W3 −400; W4 −2 000 (rent); W5 −100 −5 000
        Assert.Equal(
            ["5365.73", "6365.73", "5965.73", "3965.73", "-1134.27"],
            weeks.Take(5).Select(w => Amount(w.GetProperty("closing"))));
        Assert.Equal(("2026-12-07", "2026-12-13"), (weeks[0].GetProperty("start").GetString(), weeks[0].GetProperty("end").GetString()));
        Assert.Equal("221.91", Amount(weeks[0].GetProperty("receipts")));
        // Lowest point: week 13 after rent (02-01, 03-01), ZUS and payroll (02-08, 02-10): −1 134.27 − 2 000 − 5 100 − 2 000
        Assert.Equal("-10234.27", Amount(json.GetProperty("minimumForecastCash")));
    }

    [Fact]
    public async Task Invoices_are_paged_with_totals_over_the_whole_filtered_set()
    {
        var json = await GetJson("/api/v1/invoices?pageSize=3&page=2");

        Assert.Equal(3, json.GetProperty("items").GetArrayLength());
        Assert.Equal((2, 3, 10), (json.GetProperty("page").GetInt32(), json.GetProperty("pageSize").GetInt32(), json.GetProperty("totalCount").GetInt32()));

        var totals = json.GetProperty("totals");
        Assert.Equal(10, totals.GetProperty("count").GetInt32());
        // AR, not cancelled: paid 3 × 1.00 + open 1 000 + 500 + 200 + 50.00 EUR × 4.4382 (221.91) = 1 924.91
        Assert.Equal("1924.91", Amount(totals.GetProperty("receivables")));
        Assert.Equal("700.00", Amount(totals.GetProperty("payables")));
        // Overdue: two receivables and one payable; only receivables are summed.
        Assert.Equal(3, totals.GetProperty("overdueCount").GetInt32());
        Assert.Equal("700.00", Amount(totals.GetProperty("overdueReceivables")));
    }

    [Fact]
    public async Task Invoice_rows_carry_money_as_strings_with_currency()
    {
        var json = await GetJson("/api/v1/invoices?currency=EUR");

        var row = Assert.Single(json.GetProperty("items").EnumerateArray());
        Assert.Equal("B-1", row.GetProperty("number").GetString());
        Assert.Equal("Customer B", row.GetProperty("counterpartyName").GetString());
        Assert.Equal(("AR", "Open"), (row.GetProperty("direction").GetString(), row.GetProperty("status").GetString()));
        Assert.Equal(JsonValueKind.String, row.GetProperty("amount").GetProperty("amount").ValueKind);
        Assert.Equal(("50.00", "EUR"), (Amount(row.GetProperty("amount")), row.GetProperty("amount").GetProperty("currency").GetString()));
        Assert.Equal("221.91", Amount(row.GetProperty("amountPln")));
        Assert.Equal(0, row.GetProperty("daysOverdue").GetInt32());
    }

    [Fact]
    public async Task Filters_combine_and_are_case_insensitive()
    {
        var json = await GetJson("/api/v1/invoices?direction=ap&status=open");

        Assert.Equal(2, json.GetProperty("totalCount").GetInt32());
        Assert.Equal("700.00", Amount(json.GetProperty("totals").GetProperty("payables")));
        Assert.Equal("0.00", Amount(json.GetProperty("totals").GetProperty("receivables")));
        Assert.All(json.GetProperty("items").EnumerateArray(), r => Assert.Equal("AP", r.GetProperty("direction").GetString()));
    }

    [Theory]
    [InlineData("pageSize=1001", "pageSize")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("page=0", "page")]
    [InlineData("currency=CHF", "currency")]
    [InlineData("currency=1", "currency")] // enum numbers are not accepted
    [InlineData("status=Unknown", "status")]
    public async Task Invalid_query_is_a_400_problem_details(string query, string field)
    {
        using var session = await api.DemoAsync();
        using var response = await session.GetAsync($"/api/v1/invoices?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Fx_exposure_shows_net_position_and_the_NBP_table()
    {
        var json = await GetJson("/api/v1/fx/exposure");

        var rows = json.GetProperty("rows").EnumerateArray().ToDictionary(r => r.GetProperty("currency").GetString()!);
        var eur = rows["EUR"];
        // 50.00 open AR + 100.00 cash = 150.00 EUR × 4.4382 = 665.73 PLN
        Assert.Equal("150.00", Amount(eur.GetProperty("net")));
        Assert.Equal("665.73", Amount(eur.GetProperty("netPln")));
        Assert.Equal("4.4382", eur.GetProperty("midRate").GetString());
        Assert.Equal(("238/A/NBP/2026", "2026-12-08"), (eur.GetProperty("tableNo").GetString(), eur.GetProperty("tableDate").GetString()));
        Assert.Equal(("0.00", "0.00"), (Amount(rows["USD"].GetProperty("net")), Amount(rows["USD"].GetProperty("netPln"))));
    }
}
