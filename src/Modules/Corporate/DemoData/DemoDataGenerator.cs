using Skarbnik.Core.Fx;
using Skarbnik.Corporate.Application.Calculations;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.DemoData;

/// <summary>
/// Generates the demo company (SPEC §1.1, F9): a ~45-person Warsaw services company with about
/// 2 000 invoices over 18 months in PLN, EUR and USD, one customer at roughly 40% of revenue,
/// a slow payer with overdue invoices, payroll, social security and rent.
/// <para>
/// Deterministic: the same seed and the same <c>today</c> always produce the same data, so tests and
/// demos are reproducible. All amounts are integers in minor units — no floating point (SPEC §5.3).
/// All names are invented and labelled as demo data in the UI (AGENTS.md §8).
/// </para>
/// </summary>
public static class DemoDataGenerator
{
    public const int DefaultSeed = 20_261_208;

    /// <summary>
    /// Where the lowest week of the 13-week forecast sits on any date: inside the demo rule's warning band
    /// (1.0–1.5 M PLN, <see cref="DemoLimitRules"/>), in the middle, so the demo always shows a cash warning next to the
    /// concentration breach. Without this the minimum follows the payroll calendar and is above the band on about
    /// one day in five.
    /// </summary>
    public const long ForecastMinimumTargetPlnMinor = 125_000_000;

    // Fixed rates for that calibration (close to NBP table A in December 2026), so the generator stays pure and
    // offline. With real rates the minimum lands near the target, not on it; the ±250 000 PLN margin to either
    // threshold absorbs that, and DemoLimitRulesTests checks every day of a year against the real NBP snapshot.
    private static readonly FxRateTable CalibrationRates = new(
    [
        new FxRatePoint("EUR", DateOnly.MinValue, 4.40m, "calibration"),
        new FxRatePoint("USD", DateOnly.MinValue, 4.05m, "calibration"),
    ]);
    private const int HistoryMonths = 18;

    private sealed record CustomerProfile(
        string Name, Currency Currency, int InvoicesPerMonth, long MinMajor, long MaxMajor,
        int PaymentTermDays, int MedianDelayDays, bool StopsPaying = false);

    private sealed record SupplierProfile(
        string Name, Currency Currency, long MinMajor, long MaxMajor, int PaymentTermDays, bool Monthly);

    // The anchor customer (~40% of revenue) comes first. Amounts are in major units per invoice.
    private static readonly CustomerProfile[] Customers =
    [
        new("Nordhafen Logistik GmbH", Currency.EUR, 3, 23_000, 29_000, 30, 12),
        new("Baltic Freight Systems Ltd", Currency.EUR, 2, 2_200, 3_800, 30, 3),
        new("Orava Retail Group", Currency.EUR, 2, 1_800, 3_400, 45, 0),
        new("Helvetia Insurtech AG", Currency.EUR, 2, 1_800, 3_600, 30, 5),
        new("Lumen Health Analytics BV", Currency.EUR, 2, 1_600, 3_200, 30, 2),
        new("Kestrel Payments Ltd", Currency.EUR, 2, 1_600, 3_000, 14, 0),
        new("Danube Energy Trading s.r.o.", Currency.EUR, 2, 1_600, 3_600, 30, 20, StopsPaying: true),
        new("Fjord Maritime AS", Currency.EUR, 2, 1_600, 3_000, 30, 1),
        new("Brightwater Media Inc.", Currency.USD, 2, 2_200, 4_200, 30, 7),
        new("Cedar Ridge Software LLC", Currency.USD, 2, 2_000, 3_800, 30, 4),
        new("Harborline Robotics Inc.", Currency.USD, 2, 1_800, 3_600, 45, 10),
        new("Summit Ledger Corp.", Currency.USD, 2, 1_800, 3_400, 30, 0),
        new("Wawel Bank Services S.A.", Currency.PLN, 2, 9_000, 14_000, 30, 2),
        new("Mazowsze Media Sp. z o.o.", Currency.PLN, 2, 8_000, 13_000, 21, 6),
        new("Odra Logistics Sp. z o.o.", Currency.PLN, 2, 7_000, 12_500, 30, 3),
        new("Tatry Travel Sp. z o.o.", Currency.PLN, 2, 6_500, 12_000, 14, 9),
        new("Pomorze Foods S.A.", Currency.PLN, 2, 6_500, 12_000, 30, 0),
        new("Silesia Steelworks S.A.", Currency.PLN, 2, 6_500, 12_500, 60, 15),
        new("Kraków Fintech Hub Sp. z o.o.", Currency.PLN, 2, 6_500, 12_000, 14, 1),
        new("Lublin Agro Tech Sp. z o.o.", Currency.PLN, 2, 6_500, 11_500, 30, 4),
        new("Gdańsk Port Services S.A.", Currency.PLN, 2, 6_500, 11_500, 30, 2),
        new("Poznań E-commerce Sp. z o.o.", Currency.PLN, 2, 6_500, 11_000, 14, 0),
    ];

    private static readonly SupplierProfile[] Suppliers =
    [
        new("CloudGrid Hosting Ltd", Currency.USD, 1_800, 2_600, 14, Monthly: true),
        new("DevTools Licensing Inc.", Currency.USD, 900, 1_400, 30, Monthly: true),
        new("Atlas Design Studio BV", Currency.EUR, 2_000, 6_000, 30, Monthly: false),
        new("Euro Compliance Advisors GmbH", Currency.EUR, 1_500, 3_500, 30, Monthly: false),
        new("Wisła Office Supplies Sp. z o.o.", Currency.PLN, 1_500, 5_000, 14, Monthly: true),
        new("Praga IT Contractors Sp. z o.o.", Currency.PLN, 40_000, 60_000, 14, Monthly: true),
        new("Mokotów Facility Services Sp. z o.o.", Currency.PLN, 6_000, 9_000, 14, Monthly: true),
        new("Ursynów Legal Kancelaria", Currency.PLN, 4_000, 12_000, 30, Monthly: false),
        new("Żoliborz Accounting Partners", Currency.PLN, 7_000, 8_500, 14, Monthly: true),
        new("Vistula Telecom S.A.", Currency.PLN, 2_500, 3_800, 14, Monthly: true),
        new("Bielany Training Center", Currency.PLN, 3_000, 15_000, 30, Monthly: false),
        new("Ochota Travel Agency Sp. z o.o.", Currency.PLN, 2_000, 9_000, 14, Monthly: false),
        new("Wola Recruitment Sp. z o.o.", Currency.PLN, 8_000, 20_000, 30, Monthly: false),
        new("Saska Kępa Catering", Currency.PLN, 1_000, 4_000, 14, Monthly: false),
    ];

    public static DemoDataSet Generate(DateOnly today, Guid tenantId, int seed = DefaultSeed)
    {
        var random = new Random(seed);
        var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-HistoryMonths);

        var counterparties = new List<Counterparty>();
        var invoices = new List<Invoice>();

        var customerIds = Customers.Select(c => AddCounterparty(c.Name, CounterpartyType.Customer)).ToArray();
        var supplierIds = Suppliers.Select(s => AddCounterparty(s.Name, CounterpartyType.Supplier)).ToArray();

        var arSequence = new Dictionary<(int Year, int Month), int>();
        var apSequence = new int[Suppliers.Length];

        for (var month = start; month <= today; month = month.AddMonths(1))
        {
            var daysInMonth = DateTime.DaysInMonth(month.Year, month.Month);

            // Receivables: 3–4 invoices per customer each month (4–5 for the anchor customer).
            for (var c = 0; c < Customers.Length; c++)
            {
                var profile = Customers[c];
                var count = profile.InvoicesPerMonth + random.Next(1, 3);
                for (var i = 0; i < count; i++)
                {
                    var issue = month.AddDays(random.Next(0, daysInMonth));
                    if (issue > today)
                    {
                        continue;
                    }

                    var key = (issue.Year, issue.Month);
                    arSequence[key] = arSequence.GetValueOrDefault(key) + 1;
                    var number = $"FV/{issue.Year}/{issue.Month:00}/{arSequence[key]:0000}";

                    var due = issue.AddDays(profile.PaymentTermDays);
                    var delay = profile.MedianDelayDays + random.Next(-3, 6);
                    var neverPaid = profile.StopsPaying && issue > today.AddDays(-120);
                    invoices.Add(CreateInvoice(
                        customerIds[c], number, InvoiceDirection.AR, profile.Currency,
                        Amount(profile.MinMajor, profile.MaxMajor), issue, due, neverPaid ? null : delay));
                }
            }

            // Payables: monthly subscriptions and contractors, plus occasional one-off suppliers.
            for (var s = 0; s < Suppliers.Length; s++)
            {
                var profile = Suppliers[s];
                var count = profile.Monthly ? random.Next(2, 5) : random.Next(0, 3);
                for (var i = 0; i < count; i++)
                {
                    var issue = month.AddDays(random.Next(0, daysInMonth));
                    if (issue > today)
                    {
                        continue;
                    }

                    apSequence[s]++;
                    var number = $"INV-{issue.Year}-{apSequence[s]:00000}";
                    var due = issue.AddDays(profile.PaymentTermDays);
                    invoices.Add(CreateInvoice(
                        supplierIds[s], number, InvoiceDirection.AP, profile.Currency,
                        Amount(profile.MinMajor, profile.MaxMajor), issue, due, random.Next(-2, 2)));
                }
            }
        }

        var bankBalances = new List<BankBalance>
        {
            Balance("PKO-PLN-OPERATING", Currency.PLN, 1_450_000),
            Balance("PKO-EUR-RECEIVABLES", Currency.EUR, 185_000),
            Balance("MBANK-USD-RECEIVABLES", Currency.USD, 64_000),
        };

        var recurring = new List<RecurringOutflow>
        {
            Outflow("Payroll", Currency.PLN, 660_000, dayOfMonth: 10),
            Outflow("Social security and payroll taxes (ZUS, PIT)", Currency.PLN, 215_000, dayOfMonth: 15),
            Outflow("Office rent", Currency.PLN, 48_000, dayOfMonth: 1),
            Outflow("Company cars leasing", Currency.PLN, 14_500, dayOfMonth: 20),
        };

        // Opening cash is in every week of the forecast, so moving it moves the minimum by the same amount.
        var minimum = CashForecast.Calculate(invoices, bankBalances, recurring, CalibrationRates, today).MinimumPlnMinor;
        var operating = bankBalances[0];
        var adjusted = (operating.BalanceMinor + ForecastMinimumTargetPlnMinor - minimum) / 100_000 * 100_000; // whole 1 000 PLN
        bankBalances[0] = new BankBalance
        {
            Id = operating.Id,
            TenantId = operating.TenantId,
            AccountId = operating.AccountId,
            Currency = operating.Currency,
            BalanceMinor = adjusted,
            AsOf = operating.AsOf,
        };

        return new DemoDataSet(counterparties, invoices, bankBalances, recurring);

        Guid AddCounterparty(string name, CounterpartyType type)
        {
            var id = NextId(random);
            counterparties.Add(new Counterparty { Id = id, TenantId = tenantId, Name = name, Type = type });
            return id;
        }

        // A whole amount in [min, max] major units plus random minor units (0–99), as an integer.
        long Amount(long minMajor, long maxMajor) =>
            (random.NextInt64(minMajor, maxMajor + 1) * 100) + random.Next(0, 100);

        Invoice CreateInvoice(
            Guid counterpartyId, string number, InvoiceDirection direction, Currency currency,
            long amountMinor, DateOnly issue, DateOnly due, int? paymentDelayDays)
        {
            // About 1 in 100 invoices is cancelled.
            if (random.Next(0, 100) == 0)
            {
                return NewInvoice(InvoiceStatus.Cancelled, paidDate: null);
            }

            if (paymentDelayDays is { } delay)
            {
                var paid = due.AddDays(delay);
                if (paid < issue)
                {
                    paid = issue;
                }

                if (paid <= today)
                {
                    return NewInvoice(InvoiceStatus.Paid, paid);
                }
            }

            return NewInvoice(InvoiceStatus.Open, paidDate: null);

            Invoice NewInvoice(InvoiceStatus status, DateOnly? paidDate) => new()
            {
                Id = NextId(random),
                TenantId = tenantId,
                CounterpartyId = counterpartyId,
                Number = number,
                Direction = direction,
                Currency = currency,
                AmountMinor = amountMinor,
                IssueDate = issue,
                DueDate = due,
                PaidDate = paidDate,
                Status = status,
            };
        }

        BankBalance Balance(string accountId, Currency currency, long major) => new()
        {
            Id = NextId(random),
            TenantId = tenantId,
            AccountId = accountId,
            Currency = currency,
            BalanceMinor = major * 100,
            AsOf = today,
        };

        RecurringOutflow Outflow(string name, Currency currency, long major, int dayOfMonth) => new()
        {
            Id = NextId(random),
            TenantId = tenantId,
            Name = name,
            Currency = currency,
            AmountMinor = major * 100,
            DayOfMonth = dayOfMonth,
        };
    }

    // Ids come from the seeded random generator so the whole data set is reproducible.
    private static Guid NextId(Random random)
    {
        Span<byte> bytes = stackalloc byte[16];
        random.NextBytes(bytes);
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x40); // version 4
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        return new Guid(bytes);
    }
}
