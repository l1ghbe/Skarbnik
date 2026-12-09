using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Live;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Api;
using Skarbnik.Corporate.Application;
using Xunit;

namespace Skarbnik.Api.Tests;

/// <summary>SPEC §7.3 live updates through <c>/hubs/risk</c>; §12 "change → visible in another browser &lt; 500 ms".</summary>
public sealed class LiveTests(TestApi api) : IClassFixture<TestApi>
{
    private async Task<HubConnection> ConnectAsync(TestApi.Session session)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "/hubs/risk"), o =>
            {
                o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling; // TestServer has no real sockets
                o.Headers["Cookie"] = session.CookieHeader;
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()))
            .Build();
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    private async Task PublishAsync<T>(T @event)
        where T : notnull
    {
        await using var scope = api.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantOverride>().TenantId = Tenants.Demo;
        await scope.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(@event, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_change_reaches_two_browsers_within_500_ms()
    {
        using var viewer = await api.DemoAsync();
        using var analyst = await api.SignInAsync(Roles.Analyst);
        await using var first = await ConnectAsync(viewer);
        await using var second = await ConnectAsync(analyst);
        var received = new ConcurrentDictionary<string, (InvoicesChangedMessage Message, long At)>();
        var clock = Stopwatch.StartNew();
        var both = new TaskCompletionSource();
        foreach (var (name, connection) in new[] { ("first", first), ("second", second) })
        {
            connection.On<InvoicesChangedMessage>("InvoicesChanged", m =>
            {
                received[name] = (m, clock.ElapsedMilliseconds);
                if (received.Count == 2)
                {
                    both.TrySetResult();
                }
            });
        }

        var sent = clock.ElapsedMilliseconds;
        await PublishAsync(new InvoicesChanged(
            Tenants.Demo, [], [TestApi.InvoiceId("A-4")], InvoicesChanged.DemoGeneratorSource, "Payment received", DateTimeOffset.UtcNow));
        await both.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        foreach (var (_, (message, at)) in received)
        {
            Assert.InRange(at - sent, 0, 500);
            var row = Assert.Single(message.Updated);
            Assert.Equal(TestApi.InvoiceId("A-4"), row.Id);
            Assert.Equal((InvoicesChanged.DemoGeneratorSource, "Payment received"), (message.Source, message.Description));
        }
    }

    [Fact]
    public async Task Kpis_follow_every_invoice_change()
    {
        using var viewer = await api.DemoAsync();
        await using var connection = await ConnectAsync(viewer);
        var kpis = new TaskCompletionSource<DashboardResponse>();
        connection.On<DashboardResponse>("KpisChanged", d => kpis.TrySetResult(d));

        await PublishAsync(new InvoicesChanged(Tenants.Demo, [TestApi.InvoiceId("B-1")], [], "test", "New invoice", DateTimeOffset.UtcNow));

        var dashboard = await kpis.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(13, dashboard.Forecast.Count);
    }

    [Fact]
    public async Task Alert_changes_are_pushed()
    {
        using var viewer = await api.DemoAsync();
        await using var connection = await ConnectAsync(viewer);
        var pushed = new TaskCompletionSource<AlertDto>();
        connection.On<AlertDto>("AlertChanged", a => pushed.TrySetResult(a));
        var rule = LimitRule.Create(Tenants.Demo, LimitRuleType.MinForecastCash, "cash", 150_000_000, 100_000_000);
        var alert = Alert.Open(rule, LimitScopes.Company, "Company", AlertSeverity.Warning, 125_000_000, DateTimeOffset.UtcNow).Alert;

        await PublishAsync(new AlertsChanged(Tenants.Demo, [AlertDto.From(alert, rule)]));

        var received = await pushed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal((AlertSeverity.Warning, AlertStatus.Open, LimitUnit.PlnMinor), (received.Severity, received.Status, received.Unit));
    }

    [Fact]
    public async Task Another_tenant_receives_nothing()
    {
        using var viewer = await api.DemoAsync();
        await using var connection = await ConnectAsync(viewer);
        var got = false;
        connection.On<InvoicesChangedMessage>("InvoicesChanged", _ => got = true);

        await PublishAsync(new InvoicesChanged(Guid.NewGuid(), [], [TestApi.InvoiceId("A-4")], "test", "elsewhere", DateTimeOffset.UtcNow));
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.False(got);
    }

    [Fact]
    public async Task Anonymous_clients_cannot_negotiate()
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.PostAsync("/hubs/risk/negotiate?negotiateVersion=1", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Connections_are_counted_for_the_demo_generator()
    {
        var audience = api.Services.GetRequiredService<ILiveAudience>();
        using var viewer = await api.DemoAsync();
        var connection = await ConnectAsync(viewer);

        // The server answers the handshake before OnConnectedAsync runs, so the count may lag StartAsync a little.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!audience.HasListeners && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(audience.HasListeners);
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Demo_status_tells_the_ui_whether_events_are_simulated()
    {
        using var viewer = await api.DemoAsync();
        using var response = await viewer.GetAsync("/api/v1/demo");
        var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.False(body.GetProperty("generatorEnabled").GetBoolean()); // off unless configured
        Assert.Equal(4, body.GetProperty("intervalSeconds").GetInt32());
    }
}
