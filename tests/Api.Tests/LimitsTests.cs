using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;
using Xunit;

namespace Skarbnik.Api.Tests;

/// <summary>SPEC F4 / §9 limits and alerts endpoints; step 2.5 "acknowledgement lands in the audit log".</summary>
public sealed class LimitsTests(TestApi api) : IClassFixture<TestApi>
{
    private static readonly Guid OtherTenant = new("99999999-0000-0000-0000-000000000001");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> WithDbAsync<T>(Guid tenant, Func<CoreDbContext, Task<T>> action)
    {
        await using var scope = api.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantOverride>().TenantId = tenant;
        return await action(scope.ServiceProvider.GetRequiredService<CoreDbContext>());
    }

    /// <summary>A fresh rule and an alert on it, so tests in this class do not share state.</summary>
    private Task<(LimitRule Rule, Alert Alert)> SeedAsync(AlertStatus status = AlertStatus.Open, Guid? tenant = null) =>
        WithDbAsync(tenant ?? Tenants.Demo, async db =>
        {
            var rule = LimitRule.Create(tenant ?? Tenants.Demo, LimitRuleType.MinForecastCash, $"cash {Guid.NewGuid():N}", 150_000_000, 100_000_000);
            var alert = Alert.Open(rule, LimitScopes.Company, "Company", AlertSeverity.Warning, 125_000_000, DateTimeOffset.UtcNow).Alert;
            if (status == AlertStatus.Acknowledged)
            {
                alert.Acknowledge(Guid.NewGuid(), "seen", DateTimeOffset.UtcNow);
            }
            else if (status == AlertStatus.Resolved)
            {
                alert.Resolve(DateTimeOffset.UtcNow);
            }

            db.LimitRules.Add(rule);
            db.Alerts.Add(alert);
            await db.SaveChangesAsync(Ct);
            return (rule, alert);
        });

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private static string AcknowledgeUrl(Guid id) => $"/api/v1/alerts/{id}/acknowledge";

    [Theory]
    [InlineData(Roles.Executive)]
    [InlineData(Roles.Analyst)]
    public async Task Executive_and_analyst_acknowledge_and_the_change_is_audited(string role)
    {
        var (_, alert) = await SeedAsync();
        using var user = await api.SignInAsync(role);

        using var response = await user.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "  Talking to the customer  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal("Acknowledged", body.GetProperty("status").GetString());
        Assert.Equal("Talking to the customer", body.GetProperty("acknowledgementComment").GetString());

        var audit = await WithDbAsync(Tenants.Demo, db => db.AuditEvents.AsNoTracking()
            .Where(e => e.EntityId == alert.Id.ToString() && e.Action == AlertActions.Acknowledged).ToListAsync(Ct));
        var entry = Assert.Single(audit);
        Assert.NotNull(entry.ActorId);
        Assert.Contains("Talking to the customer", entry.After, StringComparison.Ordinal);
        Assert.Contains("\"Open\"", entry.Before!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_acknowledgement_is_audited_with_the_trace_id_of_the_request()
    {
        // The gateway starts the trace and passes it on in traceparent (SPEC §13); the API joins it.
        var traceId = System.Diagnostics.ActivityTraceId.CreateRandom().ToHexString();
        var (_, alert) = await SeedAsync();
        using var analyst = await api.SignInAsync(Roles.Analyst);

        using var response = await analyst.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "traced" },
            headers: new Dictionary<string, string> { ["traceparent"] = $"00-{traceId}-00f067aa0ba902b7-01" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = await WithDbAsync(Tenants.Demo, db => db.AuditEvents.AsNoTracking()
            .SingleAsync(e => e.EntityId == alert.Id.ToString() && e.Action == AlertActions.Acknowledged, Ct));
        Assert.Equal(traceId, entry.CorrelationId);
    }

    [Fact]
    public async Task Viewer_and_demo_cannot_acknowledge()
    {
        var (_, alert) = await SeedAsync();
        using var viewer = await api.SignInAsync(Roles.Viewer);
        using var demo = await api.DemoAsync();

        using var byViewer = await viewer.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "x" });
        using var byDemo = await demo.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "x" });

        Assert.Equal(HttpStatusCode.Forbidden, byViewer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byDemo.StatusCode);
        var stored = await WithDbAsync(Tenants.Demo, db => db.Alerts.AsNoTracking().SingleAsync(a => a.Id == alert.Id, Ct));
        Assert.Equal(AlertStatus.Open, stored.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task A_comment_is_required(string? comment)
    {
        var (_, alert) = await SeedAsync();
        using var analyst = await api.SignInAsync(Roles.Analyst);

        using var response = await analyst.PostAsync(AcknowledgeUrl(alert.Id), new { comment });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_too_long_comment_is_refused()
    {
        var (_, alert) = await SeedAsync();
        using var analyst = await api.SignInAsync(Roles.Analyst);

        using var response = await analyst.PostAsync(AcknowledgeUrl(alert.Id), new { comment = new string('a', Alert.MaxCommentLength + 1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(AlertStatus.Acknowledged)]
    [InlineData(AlertStatus.Resolved)]
    public async Task Only_an_open_alert_can_be_acknowledged(AlertStatus status)
    {
        var (_, alert) = await SeedAsync(status);
        using var analyst = await api.SignInAsync(Roles.Analyst);

        using var response = await analyst.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "again" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Another_tenants_alert_is_not_found()
    {
        var (_, foreign) = await SeedAsync(tenant: OtherTenant);
        using var executive = await api.SignInAsync(Roles.Executive);

        using var response = await executive.PostAsync(AcknowledgeUrl(foreign.Id), new { comment = "mine?" });
        using var list = await executive.GetAsync("/api/v1/alerts?pageSize=200");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var ids = (await JsonAsync(list)).GetProperty("items").EnumerateArray().Select(a => a.GetProperty("id").GetGuid());
        Assert.DoesNotContain(foreign.Id, ids);
    }

    [Fact]
    public async Task Acknowledging_needs_the_anti_forgery_token()
    {
        var (_, alert) = await SeedAsync();
        using var analyst = await api.SignInAsync(Roles.Analyst);

        using var response = await analyst.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "x" }, withAntiforgery: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_acknowledgement_is_pushed_to_other_viewers()
    {
        var (_, alert) = await SeedAsync();
        using var viewer = await api.DemoAsync();
        await using var connection = await api.ConnectHubAsync(viewer);
        var pushed = new TaskCompletionSource<AlertDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<AlertDto>("AlertChanged", a =>
        {
            if (a.Id == alert.Id)
            {
                pushed.TrySetResult(a);
            }
        });
        using var analyst = await api.SignInAsync(Roles.Analyst);

        using var response = await analyst.PostAsync(AcknowledgeUrl(alert.Id), new { comment = "on it" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var received = await pushed.Task.WaitAsync(TimeSpan.FromSeconds(5), Ct);
        Assert.Equal(AlertStatus.Acknowledged, received.Status);
    }

    [Fact]
    public async Task Alerts_list_shows_active_ones_by_default_and_history_on_request()
    {
        var (_, open) = await SeedAsync();
        var (_, acknowledged) = await SeedAsync(AlertStatus.Acknowledged);
        var (_, resolved) = await SeedAsync(AlertStatus.Resolved);
        using var viewer = await api.DemoAsync();

        async Task<List<Guid>> Ids(string url)
        {
            using var response = await viewer.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return [.. (await JsonAsync(response)).GetProperty("items").EnumerateArray().Select(a => a.GetProperty("id").GetGuid())];
        }

        var active = await Ids("/api/v1/alerts?pageSize=200");
        var history = await Ids("/api/v1/alerts?status=Resolved&pageSize=200");

        Assert.Contains(open.Id, active);
        Assert.Contains(acknowledged.Id, active);
        Assert.DoesNotContain(resolved.Id, active);
        Assert.Contains(resolved.Id, history);
        Assert.DoesNotContain(open.Id, history);
    }

    [Theory]
    [InlineData("/api/v1/alerts?status=Closed")]
    [InlineData("/api/v1/alerts?pageSize=201")]
    [InlineData("/api/v1/alerts?page=0")]
    public async Task Bad_alert_queries_are_refused(string url)
    {
        using var viewer = await api.DemoAsync();

        using var response = await viewer.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Limits_show_each_rule_with_its_current_evaluation()
    {
        var concentration = await WithDbAsync(Tenants.Demo, async db =>
        {
            var rule = LimitRule.Create(Tenants.Demo, LimitRuleType.CustomerConcentration, "Single customer share", 2500, 3500);
            db.LimitRules.Add(rule);
            await db.SaveChangesAsync(Ct);
            return rule;
        });
        using var viewer = await api.DemoAsync();

        using var response = await viewer.GetAsync("/api/v1/limits");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rule = (await JsonAsync(response)).GetProperty("rules").EnumerateArray()
            .Single(r => r.GetProperty("id").GetGuid() == concentration.Id);
        Assert.Equal("BasisPoints", rule.GetProperty("unit").GetString());
        Assert.Equal("AboveIsWorse", rule.GetProperty("direction").GetString());
        var worst = rule.GetProperty("worst").EnumerateArray().ToList();
        Assert.NotEmpty(worst); // the test data has customers with revenue
        Assert.True(worst.Count <= 5);
        var values = worst.Select(o => o.GetProperty("value").GetInt64()).ToList();
        Assert.Equal(values.OrderDescending(), values); // biggest share first
        Assert.Equal(worst[0].GetProperty("status").GetString(), rule.GetProperty("status").GetString());
    }
}
