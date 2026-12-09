using Skarbnik.Core.Fx;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <summary>
/// SPEC §6 "Amount in PLN": amount × NBP mid rate of the table in force on the valuation date.
/// Returns <em>unrounded</em> PLN minor units: callers sum first and round once (SPEC §6.1).
/// Both sides have two decimals, so minor × rate is already PLN minor units.
/// </summary>
public static class Pln
{
    public static decimal Minor(long amountMinor, Currency currency, FxRateTable rates, DateOnly valuationDate) =>
        amountMinor * rates.Require(currency.ToString(), valuationDate).MidRate;
}
