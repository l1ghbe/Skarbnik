using Skarbnik.Corporate.Application.Calculations;
using Skarbnik.Corporate.Domain;
using Xunit;
using static Skarbnik.Corporate.Tests.Calc;

namespace Skarbnik.Corporate.Tests;

/// <summary>SPEC §6: every formula with expected values computed by hand (shown in the comments).</summary>
public sealed class CalculationTests
{
    [Fact]
    public void Amount_in_PLN_uses_the_table_in_force_on_the_valuation_date()
    {
        // 100.00 EUR on Wed 2026-12-09 → table of Tue 12-08 (4.40) → 440.00 PLN = 44 000 grosze.
        Assert.Equal(44_000m, Pln.Minor(100_00, Currency.EUR, Rates, Today));
        // Sunday 12-06 → Friday 12-04 table (4.00) → 400.00 PLN.
        Assert.Equal(40_000m, Pln.Minor(100_00, Currency.EUR, Rates, D(2026, 12, 6)));
        Assert.Equal(12_345m, Pln.Minor(123_45, Currency.PLN, Rates, Today));
        // Before the first table: a data error, never a silent zero.
        Assert.Throws<InvalidOperationException>(() => Pln.Minor(1, Currency.EUR, Rates, D(2026, 1, 1)));
    }

    [Fact]
    public void Overdue_means_open_and_due_before_today()
    {
        Assert.False(Overdue.IsOverdue(Ar(CustomerA, Currency.PLN, 1, Today), Today));            // due today: not yet
        Assert.Equal(1, Overdue.DaysOverdue(Ar(CustomerA, Currency.PLN, 1, D(2026, 12, 8)), Today));
        Assert.Equal(39, Overdue.DaysOverdue(Ar(CustomerA, Currency.PLN, 1, D(2026, 10, 31)), Today));
        Assert.False(Overdue.IsOverdue(Ar(CustomerA, Currency.PLN, 1, D(2026, 1, 1), InvoiceStatus.Paid, D(2026, 1, 2)), Today));
        Assert.False(Overdue.IsOverdue(Ar(CustomerA, Currency.PLN, 1, D(2026, 1, 1), InvoiceStatus.Cancelled), Today));
    }

    [Fact]
    public void Overdue_receivables_are_rounded_once_after_summing()
    {
        // Two overdue 0.01 EUR receivables at 4.40: 4.4 + 4.4 = 8.8 → 9 grosze.
        // Rounding each first would give 4 + 4 = 8. The AP and the not-yet-due AR are excluded.
        Invoice[] invoices =
        [
            Ar(CustomerA, Currency.EUR, 1, D(2026, 12, 1)),
            Ar(CustomerB, Currency.EUR, 1, D(2026, 11, 1)),
            Ar(CustomerB, Currency.EUR, 500_00, D(2026, 12, 31)),
            Ap(Currency.EUR, 700_00, D(2026, 11, 1)),
        ];

        Assert.Equal(9, Overdue.ReceivablesPlnMinor(invoices, Rates, Today));
    }

    [Fact]
    public void Net_FX_exposure_is_open_AR_minus_open_AP_plus_cash_at_the_latest_table()
    {
        Invoice[] invoices =
        [
            Ar(CustomerA, Currency.EUR, 1_000_00, D(2026, 12, 20)),
            Ap(Currency.EUR, 300_00, D(2026, 12, 20)),
            Ar(CustomerA, Currency.EUR, 999_00, D(2026, 11, 1), InvoiceStatus.Paid, D(2026, 11, 5)),  // not open
            Ar(CustomerA, Currency.EUR, 777_00, D(2026, 11, 1), InvoiceStatus.Cancelled),            // not open
            Ap(Currency.USD, 20_00, D(2026, 12, 20)),
            Ar(CustomerB, Currency.PLN, 5_000_00, D(2026, 12, 20)),                                  // PLN: no exposure
        ];
        var balances = new[]
        {
            Cash("EUR-1", Currency.EUR, 200_00),
            Cash("EUR-1", Currency.EUR, 50_000_00, D(2026, 12, 1)), // older balance of the same account: ignored
            Cash("USD-1", Currency.USD, 50_00),
        };

        var lines = FxExposure.Calculate(invoices, balances, Rates, Today);

        // EUR: 1 000.00 − 300.00 + 200.00 = 900.00 EUR × 4.40 = 3 960.00 PLN.
        var eur = Assert.Single(lines, l => l.Currency == Currency.EUR);
        Assert.Equal((1_000_00, 300_00, 200_00, 900_00), (eur.OpenReceivablesMinor, eur.OpenPayablesMinor, eur.CashMinor, eur.NetMinor));
        Assert.Equal(3_960_00, eur.NetPlnMinor);
        Assert.Equal(("237/A/NBP/2026", D(2026, 12, 8), 4.40m), (eur.TableNo, eur.TableDate, eur.MidRate));
        // USD: 0 − 20.00 + 50.00 = 30.00 USD × 4.00 = 120.00 PLN.
        var usd = Assert.Single(lines, l => l.Currency == Currency.USD);
        Assert.Equal((30_00, 120_00), (usd.NetMinor, usd.NetPlnMinor));
    }

    [Fact]
    public void Concentration_uses_trailing_12_months_of_revenue_at_issue_date_rates()
    {
        Invoice[] invoices =
        [
            // A: 600.00 PLN + 150.00 EUR issued 2026-06-01 at that day's 4.00 (not today's 4.40) = 600 + 600 = 1 200.00
            Ar(CustomerA, Currency.PLN, 600_00, D(2026, 4, 1), issue: D(2026, 3, 1)),
            Ar(CustomerA, Currency.EUR, 150_00, D(2026, 7, 1), InvoiceStatus.Paid, D(2026, 7, 3), issue: D(2026, 6, 1)),
            // B: 1 000.00 PLN issued today (included)
            Ar(CustomerB, Currency.PLN, 1_000_00, D(2027, 1, 8), issue: Today),
            // Excluded: cancelled; issued exactly 12 months ago (window is (today − 12m, today]); payables.
            Ar(CustomerB, Currency.PLN, 5_000_00, D(2026, 5, 1), InvoiceStatus.Cancelled, issue: D(2026, 4, 1)),
            Ar(CustomerB, Currency.PLN, 7_000_00, D(2026, 1, 8), InvoiceStatus.Paid, D(2026, 1, 8), issue: D(2025, 12, 9)),
            Ap(Currency.PLN, 3_000_00, D(2026, 6, 1)),
        ];

        var shares = Concentration.Calculate(invoices, Rates, Today);

        // Total 2 200.00 → A = 1 200 / 2 200 = 6/11, B = 1 000 / 2 200 = 5/11.
        Assert.Equal([CustomerA, CustomerB], shares.Select(s => s.CustomerId));
        Assert.Equal(1_200_00, shares[0].RevenuePlnMinor);
        Assert.Equal(1_200_00m / 2_200_00m, shares[0].Share);
        Assert.Equal(1_000_00m / 2_200_00m, shares[1].Share);
        Assert.Empty(Concentration.Calculate([], Rates, Today));
    }

    [Theory]
    [InlineData(new int[0], 0)]
    [InlineData(new[] { 5 }, 5)]
    [InlineData(new[] { 7, -4, 2 }, 2)]     // odd: the middle one
    [InlineData(new[] { 1, 3 }, 2)]         // even: (1 + 3) / 2
    [InlineData(new[] { 2, 1 }, 2)]         // (1 + 2) / 2 = 1.5 → 2 (to even)
    [InlineData(new[] { 3, 2 }, 2)]         // (2 + 3) / 2 = 2.5 → 2 (to even)
    [InlineData(new[] { -3, -2 }, -2)]      // early payers: −2.5 → −2
    public void Median_payment_delay(int[] delays, int expected) => Assert.Equal(expected, PaymentDelay.Median(delays));

    [Fact]
    public void Expected_receipt_is_due_date_plus_the_customers_median_delay()
    {
        Invoice[] history =
        [
            Paid(CustomerA, D(2026, 10, 1), D(2026, 10, 6)),  // +5
            Paid(CustomerA, D(2026, 11, 1), D(2026, 11, 4)),  // +3
            Paid(CustomerA, D(2026, 11, 10), D(2026, 11, 17)), // +7
            Paid(CustomerA, D(2026, 12, 1), D(2026, 12, 31)),  // paid "after today": ignored
            Ap(Currency.PLN, 1, D(2026, 10, 1), InvoiceStatus.Paid, D(2026, 12, 1)), // supplier: ignored
        ];

        var medians = PaymentDelay.MedianByCustomer(history, Today);

        Assert.Equal(5, medians[CustomerA]); // median of 3, 5, 7
        Assert.Equal(D(2026, 12, 15), PaymentDelay.ExpectedReceipt(Ar(CustomerA, Currency.PLN, 1, D(2026, 12, 10)), medians));
        Assert.Equal(D(2026, 12, 10), PaymentDelay.ExpectedReceipt(Ar(CustomerB, Currency.PLN, 1, D(2026, 12, 10)), medians)); // no history → 0
    }

    [Fact]
    public void Monthly_outflow_occurrences()
    {
        Assert.Equal(
            [D(2026, 12, 10), D(2027, 1, 10), D(2027, 2, 10)],
            CashForecast.Occurrences(Monthly("Payroll", 1, 10), Today, D(2027, 2, 28)));
        Assert.Empty(CashForecast.Occurrences(Monthly("ZUS", 1, 8), Today, D(2026, 12, 31)));
    }

    [Fact]
    public void Thirteen_week_forecast_week_by_week()
    {
        Invoice[] invoices =
        [
            // Customer A pays 5 days late (median of 5, 3, 7).
            Paid(CustomerA, D(2026, 10, 1), D(2026, 10, 6)),
            Paid(CustomerA, D(2026, 11, 1), D(2026, 11, 4)),
            Paid(CustomerA, D(2026, 11, 10), D(2026, 11, 17)),
            Ar(CustomerA, Currency.PLN, 1_000_00, D(2026, 12, 10)), // expected 12-15 → week 2
            Ar(CustomerA, Currency.PLN, 500_00, D(2026, 12, 1)),    // expected 12-06, already passed → left out
            Ar(CustomerA, Currency.PLN, 200_00, D(2026, 12, 3)),    // expected 12-08 (week 1, before today) → left out
            Ar(CustomerB, Currency.EUR, 50_00, D(2026, 12, 11)),    // no history → 12-11, week 1: 50 × 4.40 = 220.00
            Ar(CustomerB, Currency.PLN, 9_999_00, D(2026, 12, 11), InvoiceStatus.Cancelled), // ignored
            Ap(Currency.PLN, 300_00, D(2026, 11, 20)),              // overdue payable → due now, week 1
            Ap(Currency.PLN, 400_00, D(2026, 12, 22)),              // week 3
        ];
        var balances = new[] { Cash("PLN-1", Currency.PLN, 10_000_00), Cash("EUR-1", Currency.EUR, 100_00) };
        RecurringOutflow[] outflows =
        [
            Monthly("Payroll", 5_000_00, 10), // 12-10 (week 1), 01-10 (week 5)
            Monthly("ZUS", 100_00, 8),        // 12-08 is before today → skipped; 01-08 (week 5)
            Monthly("Rent", 2_000_00, 1),     // 01-01 (week 4)
        ];

        var weeks = CashForecast.Calculate(invoices, balances, outflows, Rates, Today).Weeks;

        Assert.Equal(13, weeks.Count);
        Assert.Equal((D(2026, 12, 7), D(2026, 12, 13)), (weeks[0].Start, weeks[0].End));
        Assert.Equal(D(2027, 3, 7), weeks[12].End);
        // Opening = 10 000.00 PLN + 100.00 EUR × 4.40 = 10 440.00
        // W1: + 220.00 − 300.00 − 5 000.00 = 5 360.00
        // W2: + 1 000.00 = 6 360.00   W3: − 400.00 = 5 960.00   W4: − 2 000.00 = 3 960.00
        // W5: − 100.00 − 5 000.00 = −1 140.00
        Assert.Equal((1_044_000L, 22_000L, 30_000L, 500_000L, 536_000L),
            (weeks[0].OpeningPlnMinor, weeks[0].ReceiptsPlnMinor, weeks[0].PayablesPlnMinor, weeks[0].RecurringOutflowsPlnMinor, weeks[0].ClosingPlnMinor));
        Assert.Equal([536_000L, 636_000L, 596_000L, 396_000L, -114_000L], weeks.Take(5).Select(w => w.ClosingPlnMinor));
        Assert.All(weeks.Skip(1).Zip(weeks), p => Assert.Equal(p.Second.ClosingPlnMinor, p.First.OpeningPlnMinor));
        Assert.All(weeks, w => Assert.Equal(
            w.OpeningPlnMinor + w.ReceiptsPlnMinor - w.PayablesPlnMinor - w.RecurringOutflowsPlnMinor, w.ClosingPlnMinor));
    }

    [Fact]
    public void Minimum_forecast_cash_is_the_lowest_closing_balance()
    {
        var forecast = CashForecast.Calculate([], [Cash("PLN-1", Currency.PLN, 1_000_00)], [Monthly("Rent", 400_00, 1)], Rates, Today);

        // Rent on 01-01, 02-01, 03-01 inside the 13 weeks: 1 000 − 3 × 400 = −200.00 at the end.
        Assert.Equal(-200_00, forecast.MinimumPlnMinor);
        Assert.Equal(forecast.Weeks[^1].ClosingPlnMinor, forecast.MinimumPlnMinor);
    }

    [Fact]
    public void Runway_divides_cash_by_average_monthly_net_outflow_of_the_last_3_months()
    {
        Invoice[] invoices =
        [
            // Inflow: 1 000.00 EUR paid 10-01 at that day's table (09-30: 4.25) = 4 250.00
            Ar(CustomerA, Currency.EUR, 1_000_00, D(2026, 9, 25), InvoiceStatus.Paid, D(2026, 10, 1)),
            // Paid exactly 3 months ago: outside the window (today − 3 months, today]
            Ar(CustomerA, Currency.PLN, 2_000_00, D(2026, 9, 1), InvoiceStatus.Paid, D(2026, 9, 9)),
            // Outflow: 10 000.00 PLN supplier payment
            Ap(Currency.PLN, 10_000_00, D(2026, 11, 15), InvoiceStatus.Paid, D(2026, 11, 15)),
            Ar(CustomerA, Currency.PLN, 50_000_00, D(2026, 12, 20)), // open: not a cash flow
        ];
        // Payroll 5 000.00 on 09-10, 10-10, 11-10 = 15 000.00 (12-10 is after today)
        RecurringOutflow[] outflows = [Monthly("Payroll", 5_000_00, 10)];

        var runway = Runway.Calculate(invoices, [Cash("PLN-1", Currency.PLN, 300_000_00)], outflows, Rates, Today);

        // Net outflow = (10 000 + 15 000 − 4 250) / 3 = 6 916.67 per month; 300 000 / 6 916.666… = 43.37 months
        Assert.Equal((425_000L, 2_500_000L, 691_667L), (runway.InflowsPlnMinor, runway.OutflowsPlnMinor, runway.AverageMonthlyNetOutflowPlnMinor));
        Assert.Equal(43.37m, runway.Months);
    }

    [Fact]
    public void Runway_is_infinite_on_net_inflow()
    {
        Invoice[] invoices = [Ar(CustomerA, Currency.PLN, 100_000_00, D(2026, 11, 1), InvoiceStatus.Paid, D(2026, 11, 2))];

        var runway = Runway.Calculate(invoices, [Cash("PLN-1", Currency.PLN, 1_00)], [Monthly("Rent", 1_000_00, 1)], Rates, Today);

        Assert.Null(runway.Months);
    }
}
