using Microsoft.AspNetCore.SignalR;
using Skarbnik.Core.Events;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Api;
using Skarbnik.Corporate.Application;

namespace Skarbnik.Api.Live;

/// <summary>
/// Invoices changed → push the changed rows and the recalculated KPIs to the tenant (SPEC §7.3 step 3).
/// One committed change is one push, so a burst of edits does not recalculate per row.
/// </summary>
internal sealed class InvoicesChangedPush(
    IHubContext<RiskHub, IRiskClient> hub, ICorporateReadModel data, IFxRateTableProvider fx, IBusinessClock clock)
    : IEventHandler<InvoicesChanged>
{
    public async Task HandleAsync(InvoicesChanged change, CancellationToken ct)
    {
        var (snapshot, rates, today) = (await data.LoadAsync(ct), await fx.GetAsync(ct), clock.Today);
        var names = snapshot.Counterparties.ToDictionary(c => c.Id, c => c.Name);
        var byId = snapshot.Invoices.ToDictionary(i => i.Id);
        List<InvoiceRowDto> Rows(IEnumerable<Guid> ids) =>
            [.. ids.Where(byId.ContainsKey).Select(id => CorporateViews.Row(byId[id], names, rates, today))];

        var group = hub.Clients.Group(RiskHub.TenantGroup(change.TenantId));
        await group.InvoicesChanged(new InvoicesChangedMessage(
            Rows(change.Added), Rows(change.Updated), [], change.Source, change.Description, change.OccurredAt));
        await group.KpisChanged(CorporateViews.Dashboard(snapshot, rates, today));
    }
}

/// <summary>Alert state changes → push each alert to its tenant (SPEC §7.3 <c>alertChanged</c>).</summary>
internal sealed class AlertsChangedPush(IHubContext<RiskHub, IRiskClient> hub) : IEventHandler<AlertsChanged>
{
    public async Task HandleAsync(AlertsChanged change, CancellationToken ct)
    {
        var group = hub.Clients.Group(RiskHub.TenantGroup(change.TenantId));
        foreach (var alert in change.Alerts)
        {
            await group.AlertChanged(alert);
        }
    }
}
