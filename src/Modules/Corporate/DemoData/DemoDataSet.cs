using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.DemoData;

/// <summary>Everything the demo company needs, generated in memory before it is written to the database.</summary>
public sealed record DemoDataSet(
    IReadOnlyList<Counterparty> Counterparties,
    IReadOnlyList<Invoice> Invoices,
    IReadOnlyList<BankBalance> BankBalances,
    IReadOnlyList<RecurringOutflow> RecurringOutflows);
