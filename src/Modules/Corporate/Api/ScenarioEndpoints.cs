using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Limits.Api;
using Skarbnik.Core.Security;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Api;

/// <param name="Shocks">Relative move per currency from today, e.g. <c>{ "EUR": -0.05, "USD": 0.03 }</c>.</param>
public sealed record FxShockRequest(IReadOnlyDictionary<string, decimal>? Shocks);

/// <summary>The numbers one side of the comparison shows.</summary>
public sealed record ScenarioView(
    DashboardResponse Dashboard, IReadOnlyList<FxExposureRowDto> Exposure, IReadOnlyList<LimitRuleDto> Limits);

public sealed record FxShockResponse(IReadOnlyDictionary<string, decimal> Shocks, ScenarioView Baseline, ScenarioView Scenario);

/// <summary>What-if scenarios (SPEC F5): stateless calculations on the live data; nothing is stored.</summary>
public static class ScenarioEndpoints
{
    /// <summary>Largest move accepted either way: ±50% is far beyond any realistic daily FX shock.</summary>
    public const decimal MaxShock = 0.5m;

    public static IEndpointRouteBuilder MapScenarioEndpoints(this IEndpointRouteBuilder app)
    {
        // Every role, the demo Viewer included, may run scenarios: they change nothing (SPEC §3, checkpoint 3).
        // It is a POST with a body, so it carries the anti-forgery token like every other POST.
        app.MapGroup("/api/v1/scenarios").RequireAuthorization(Policies.RiskRead).WithTags("Scenarios")
            .MapPost("/fx-shock", FxShock)
            .RequireAntiforgeryToken()
            .WithName("RunFxShock")
            .WithSummary("Exposure, forecast and limit status with FX rates moved from today on, next to the baseline.");
        return app;
    }

    internal static async Task<Results<Ok<FxShockResponse>, ValidationProblem>> FxShock(
        FxShockRequest request,
        ICorporateReadModel data,
        IFxRateTableProvider fx,
        IBusinessClock clock,
        LimitPreview limits,
        CancellationToken ct)
    {
        var errors = Validate(request.Shocks);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var shocks = request.Shocks!;
        var (snapshot, rates, today) = (await data.LoadAsync(ct), await fx.GetAsync(ct), clock.Today);
        var shocked = rates.WithShock(shocks, today);

        async Task<ScenarioView> View(FxRateTable table) => new(
            CorporateViews.Dashboard(snapshot, table, today),
            CorporateViews.Exposure(snapshot, table, today),
            await limits.EvaluateAsync(CorporateLimitMetrics.Measure(snapshot, table, today), ct));

        return TypedResults.Ok(new FxShockResponse(shocks, await View(rates), await View(shocked)));
    }

    private static Dictionary<string, string[]> Validate(IReadOnlyDictionary<string, decimal>? shocks)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var foreign = Enum.GetNames<Currency>().Where(c => c != FxRateTable.BaseCurrency).ToList();
        if (shocks is null || shocks.Count == 0)
        {
            errors["shocks"] = [$"Give at least one shock, e.g. {{ \"EUR\": -0.05 }}. Currencies: {string.Join(", ", foreign)}."];
            return errors;
        }

        foreach (var (currency, shock) in shocks)
        {
            if (!foreign.Contains(currency, StringComparer.Ordinal))
            {
                errors[$"shocks.{currency}"] = [$"Unknown currency; use one of: {string.Join(", ", foreign)}."];
            }
            else if (shock is < -MaxShock or > MaxShock || decimal.Round(shock, 4) != shock)
            {
                errors[$"shocks.{currency}"] = [$"Must be between {-MaxShock} and {MaxShock} with at most 4 decimal places (−0.05 = −5%)."];
            }
        }

        return errors;
    }
}
