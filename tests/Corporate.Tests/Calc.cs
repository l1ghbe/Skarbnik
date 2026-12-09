using Skarbnik.Core.Fx;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Tests;

/// <summary>Small builders for hand-computed calculation tests.</summary>
internal static class Calc
{
    /// <summary>Wednesday. ISO week 1 of the forecast = Mon 2026-12-07 … Sun 2026-12-13.</summary>
    public static readonly DateOnly Today = new(2026, 12, 9);

    public static readonly Guid CustomerA = new("00000000-0000-0000-0000-00000000000a");
    public static readonly Guid CustomerB = new("00000000-0000-0000-0000-00000000000b");
    public static readonly Guid SupplierS = new("00000000-0000-0000-0000-000000000005");

    /// <summary>EUR: 4.00 from 2026-06-01, 4.25 from 2026-09-30, 4.00 from Fri 2026-12-04, 4.40 from Tue 2026-12-08. USD: 4.00.</summary>
    public static readonly FxRateTable Rates = new(
    [
        new("EUR", new DateOnly(2026, 6, 1), 4.00m, "104/A/NBP/2026"),
        new("EUR", new DateOnly(2026, 9, 30), 4.25m, "190/A/NBP/2026"),
        new("EUR", new DateOnly(2026, 12, 4), 4.00m, "235/A/NBP/2026"),
        new("EUR", new DateOnly(2026, 12, 8), 4.40m, "237/A/NBP/2026"),
        new("USD", new DateOnly(2026, 6, 1), 3.80m, "104/A/NBP/2026"),
        new("USD", new DateOnly(2026, 12, 8), 4.00m, "237/A/NBP/2026"),
    ]);

    public static DateOnly D(int year, int month, int day) => new(year, month, day);

    public static Invoice Ar(Guid customer, Currency currency, long minor, DateOnly due,
        InvoiceStatus status = InvoiceStatus.Open, DateOnly? paid = null, DateOnly? issue = null) =>
        Inv(customer, InvoiceDirection.AR, currency, minor, due, status, paid, issue);

    public static Invoice Ap(Currency currency, long minor, DateOnly due,
        InvoiceStatus status = InvoiceStatus.Open, DateOnly? paid = null) =>
        Inv(SupplierS, InvoiceDirection.AP, currency, minor, due, status, paid, null);

    public static Invoice Paid(Guid customer, DateOnly due, DateOnly paid) =>
        Ar(customer, Currency.PLN, 1_00, due, InvoiceStatus.Paid, paid);

    public static BankBalance Cash(string account, Currency currency, long minor, DateOnly? asOf = null) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = Guid.Empty,
        AccountId = account,
        Currency = currency,
        BalanceMinor = minor,
        AsOf = asOf ?? Today,
    };

    public static RecurringOutflow Monthly(string name, long plnMinor, int day) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = Guid.Empty,
        Name = name,
        Currency = Currency.PLN,
        AmountMinor = plnMinor,
        DayOfMonth = day,
    };

    private static Invoice Inv(Guid party, InvoiceDirection direction, Currency currency, long minor, DateOnly due,
        InvoiceStatus status, DateOnly? paid, DateOnly? issue) => new()
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            CounterpartyId = party,
            Number = "T",
            Direction = direction,
            Currency = currency,
            AmountMinor = minor,
            IssueDate = issue ?? due.AddDays(-30),
            DueDate = due,
            PaidDate = paid,
            Status = status,
        };
}
