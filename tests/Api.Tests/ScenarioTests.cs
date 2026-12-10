using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Money;
using Skarbnik.Core.Tenancy;
using Xunit;

namespace Skarbnik.Api.Tests;

/// <summary>SPEC F5 FX shock: recalculated exposure, forecast and limits next to the baseline; nothing stored.</summary>
public sealed class ScenarioTests(TestApi api) : IClassFixture<TestApi>
{
    private const string Url = "/api/v1/scenarios/fx-shock";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Shocks(params (string Currency, decimal Shock)[] shocks) =>
        new { shocks = shocks.ToDictionary(s => s.Currency, s => s.Shock) };

    private static async Task<JsonNode> JsonAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;

    private static JsonNode Row(JsonNode view, string currency) =>
        view["exposure"]!.AsArray().Single(r => r!["currency"]!.GetValue<string>() == currency)!;

    private static decimal Dec(JsonNode? node) => decimal.Parse(node!.GetValue<string>(), CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_baseline_is_exactly_what_the_dashboard_and_exposure_endpoints_return()
    {
        using var demo = await api.DemoAsync();

        using var response = await demo.PostAsync(Url, Shocks(("EUR", -0.05m)));
        using var dashboard = await demo.GetAsync("/api/v1/dashboard");
        using var exposure = await demo.GetAsync("/api/v1/fx/exposure");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var baseline = (await JsonAsync(response))["baseline"]!;
        Assert.True(JsonNode.DeepEquals(await JsonAsync(dashboard), baseline["dashboard"]));
        Assert.True(JsonNode.DeepEquals((await JsonAsync(exposure))["rows"], baseline["exposure"]));
    }

    [Fact]
    public async Task EUR_minus_5_percent_revalues_EUR_exposure_from_today_and_leaves_USD_alone()
    {
        using var demo = await api.DemoAsync();

        using var response = await demo.PostAsync(Url, Shocks(("EUR", -0.05m)));

        var body = await JsonAsync(response);
        var (before, after) = (Row(body["baseline"]!, "EUR"), Row(body["scenario"]!, "EUR"));
        Assert.Equal(Dec(before["midRate"]) * 0.95m, Dec(after["midRate"]));
        Assert.EndsWith("(scenario)", after["tableNo"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal(TestApi.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), after["tableDate"]!.GetValue<string>());
        Assert.Equal(before["net"]!.ToJsonString(), after["net"]!.ToJsonString()); // same euros…
        var netMinor = Dec(before["net"]!["amount"]) * 100m;
        Assert.Equal(MinorUnits.Format(MinorUnits.Round(netMinor * Dec(after["midRate"]))), after["netPln"]!["amount"]!.GetValue<string>()); // …worth less
        Assert.True(JsonNode.DeepEquals(Row(body["baseline"]!, "USD"), Row(body["scenario"]!, "USD")));
        Assert.Equal(-0.05m, body["shocks"]!["EUR"]!.GetValue<decimal>());
    }

    [Fact]
    public async Task A_shock_moves_cash_today_and_the_forecast()
    {
        using var demo = await api.DemoAsync();

        using var response = await demo.PostAsync(Url, Shocks(("EUR", 0.10m), ("USD", 0.10m)));

        var body = await JsonAsync(response);
        string Cash(string side) => body[side]!["dashboard"]!["cashToday"]!["amount"]!.GetValue<string>();
        Assert.NotEqual(Cash("baseline"), Cash("scenario")); // the test data holds EUR on account
        Assert.Equal(13, body["scenario"]!["dashboard"]!["forecast"]!.AsArray().Count);
    }

    [Fact]
    public async Task Limits_are_evaluated_for_both_sides_without_touching_alerts()
    {
        var ruleId = await WithDbAsync(async db =>
        {
            var rule = LimitRule.Create(Tenants.Demo, LimitRuleType.MinForecastCash, "Minimum forecast cash", 150_000_000, 100_000_000);
            db.LimitRules.Add(rule);
            await db.SaveChangesAsync(Ct);
            return rule.Id;
        });
        var (alertsBefore, auditBefore) = await CountsAsync();
        using var demo = await api.DemoAsync();

        using var response = await demo.PostAsync(Url, Shocks(("EUR", -0.20m)));

        var body = await JsonAsync(response);
        foreach (var side in new[] { "baseline", "scenario" })
        {
            var rule = body[side]!["limits"]!.AsArray().Single(r => r!["id"]!.GetValue<Guid>() == ruleId)!;
            Assert.Equal(1, rule["scopeCount"]!.GetValue<int>());
        }

        Assert.Equal((alertsBefore, auditBefore), await CountsAsync()); // a scenario stores nothing
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"shocks":{}}""")]
    [InlineData("""{"shocks":{"GBP":0.1}}""")]
    [InlineData("""{"shocks":{"PLN":0.1}}""")]
    [InlineData("""{"shocks":{"eur":0.1}}""")]
    [InlineData("""{"shocks":{"EUR":0.51}}""")]
    [InlineData("""{"shocks":{"EUR":-0.6}}""")]
    [InlineData("""{"shocks":{"EUR":0.00001}}""")]
    public async Task Bad_shocks_are_refused(string json)
    {
        using var demo = await api.DemoAsync();

        using var response = await demo.PostAsync(Url, JsonDocument.Parse(json).RootElement);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Scenarios_need_a_session_and_the_anti_forgery_token()
    {
        using var anonymous = await api.AnonymousAsync();
        using var demo = await api.DemoAsync();

        using var withoutSession = await anonymous.PostAsync(Url, Shocks(("EUR", -0.05m)));
        using var withoutToken = await demo.PostAsync(Url, Shocks(("EUR", -0.05m)), withAntiforgery: false);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutSession.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
    }

    private async Task<T> WithDbAsync<T>(Func<CoreDbContext, Task<T>> action)
    {
        await using var scope = api.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantOverride>().TenantId = Tenants.Demo;
        return await action(scope.ServiceProvider.GetRequiredService<CoreDbContext>());
    }

    private Task<(int Alerts, int Audit)> CountsAsync() =>
        WithDbAsync(async db => (await db.Alerts.CountAsync(Ct), await db.AuditEvents.CountAsync(Ct)));
}
