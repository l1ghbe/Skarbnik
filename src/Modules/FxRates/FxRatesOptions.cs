namespace Skarbnik.FxRates;

/// <summary>Configuration section "FxRates".</summary>
public sealed class FxRatesOptions
{
    public const string Section = "FxRates";

    /// <summary>Run the NBP ingestion worker. Off in tests; on in the API.</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>How far back to load history: covers the 18 months of demo invoices plus a margin.</summary>
    public int BackfillMonths { get; set; } = 19;

    /// <summary>How often to look for a new NBP table (published on business days around noon).</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromHours(3);
}
