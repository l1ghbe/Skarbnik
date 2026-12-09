namespace Skarbnik.FxRates.Domain;

/// <summary>A rate as delivered by a source (NBP or the fallback snapshot), before it is stored.</summary>
public sealed record FxRateQuote(string Currency, DateOnly EffectiveDate, decimal MidRate, string TableNo);
