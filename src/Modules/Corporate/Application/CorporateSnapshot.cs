using Microsoft.EntityFrameworkCore;
using Skarbnik.Corporate.Domain;
using Skarbnik.Corporate.Infrastructure.Persistence;

namespace Skarbnik.Corporate.Application;

/// <summary>Everything the read endpoints calculate from, for the current tenant.</summary>
public sealed record CorporateSnapshot(
    IReadOnlyList<Counterparty> Counterparties,
    IReadOnlyList<Invoice> Invoices,
    IReadOnlyList<BankBalance> BankBalances,
    IReadOnlyList<RecurringOutflow> RecurringOutflows);

/// <summary>Loads the corporate data the calculations need. Replaceable in endpoint tests.</summary>
public interface ICorporateReadModel
{
    Task<CorporateSnapshot> LoadAsync(CancellationToken ct);
}

/// <summary>
/// Reads the whole tenant (~2 000 invoices for the demo company) without change tracking; the tenant
/// filter on <see cref="CorporateDbContext"/> applies. Paging happens after the calculations, which need
/// every invoice (e.g. payment history for the forecast).
/// </summary>
internal sealed class DbCorporateReadModel(CorporateDbContext db) : ICorporateReadModel
{
    public async Task<CorporateSnapshot> LoadAsync(CancellationToken ct) => new(
        await db.Counterparties.AsNoTracking().ToListAsync(ct),
        await db.Invoices.AsNoTracking().ToListAsync(ct),
        await db.BankBalances.AsNoTracking().ToListAsync(ct),
        await db.RecurringOutflows.AsNoTracking().ToListAsync(ct));
}
