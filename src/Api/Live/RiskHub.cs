using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Live;
using Skarbnik.Core.Security;
using Skarbnik.Corporate.Api;

namespace Skarbnik.Api.Live;

/// <summary>Server → client messages of <c>/hubs/risk</c> (SPEC §9). The method names are the wire names.</summary>
public interface IRiskClient
{
    Task InvoicesChanged(InvoicesChangedMessage message);

    Task KpisChanged(DashboardResponse dashboard);

    Task AlertChanged(AlertDto alert);
}

/// <summary>
/// Live updates (SPEC §7.3). Read-only: clients cannot call anything that changes data, so a Viewer may connect.
/// Each connection joins its tenant's group; every push goes to a tenant group, never to everyone.
/// Cross-site use is blocked by the SameSite=Strict session cookie (no cookie → 401 on negotiate).
/// </summary>
[Authorize(Policy = Policies.RiskRead)]
public sealed class RiskHub(LiveAudience audience) : Hub<IRiskClient>
{
    public const string Path = "/hubs/risk";

    public static string TenantGroup(Guid tenantId) => $"tenant:{tenantId:D}";

    public override async Task OnConnectedAsync()
    {
        var tenant = Context.User?.FindFirst(SkarbnikClaims.TenantId)?.Value;
        if (!Guid.TryParse(tenant, CultureInfo.InvariantCulture, out var tenantId))
        {
            Context.Abort(); // a signed-in user always has a tenant; anything else is a bug
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, TenantGroup(tenantId));
        audience.Connected();
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        audience.Disconnected();
        await base.OnDisconnectedAsync(exception);
    }
}

/// <summary>Counts connections of this API instance; the demo generator runs only while there is one.</summary>
public sealed class LiveAudience : ILiveAudience
{
    private int _connections;

    public bool HasListeners => Volatile.Read(ref _connections) > 0;

    public void Connected() => Interlocked.Increment(ref _connections);

    public void Disconnected() => Interlocked.Decrement(ref _connections);
}
