using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Limits.Api;

/// <summary>One measured scope of a rule and how it compares with the thresholds right now.</summary>
public sealed record LimitObservationDto(string ScopeKey, string ScopeLabel, long Value, LimitStatus Status);

/// <summary>A limit rule with its current evaluation (SPEC §9 <c>GET /limits</c>).</summary>
public sealed record LimitRuleDto(
    Guid Id,
    LimitRuleType Type,
    string Name,
    LimitUnit Unit,
    LimitDirection Direction,
    long WarningThreshold,
    long BreachThreshold,
    bool Enabled,
    LimitStatus Status,
    int ScopeCount,
    IReadOnlyList<LimitObservationDto> Worst);

public sealed record LimitsResponse(IReadOnlyList<LimitRuleDto> Rules);

public sealed record AlertPageDto(IReadOnlyList<AlertDto> Items, int Page, int PageSize, int TotalCount);

public sealed record AcknowledgeAlertRequest(string? Comment);

/// <summary>Limits and alerts (SPEC §9, F4). Reading needs <see cref="Policies.RiskRead"/>; acknowledging needs
/// <see cref="Policies.AlertsAcknowledge"/> and an anti-forgery token.</summary>
public static class LimitsEndpoints
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    /// <summary>How many scopes per rule are listed, worst first (concentration has one per customer).</summary>
    public const int WorstScopes = 5;

    public static IEndpointRouteBuilder MapLimitsEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization(Policies.RiskRead).WithTags("Limits");

        api.MapGet("/limits", GetLimits).WithName("GetLimits")
            .WithSummary("Limit rules with the current value and status of their worst scopes.");
        api.MapGet("/alerts", GetAlerts).WithName("GetAlerts")
            .WithSummary("Alerts, newest change first: active ones (Open and Acknowledged) unless a status is given.");
        api.MapPost("/alerts/{id:guid}/acknowledge", Acknowledge)
            .RequireAuthorization(Policies.AlertsAcknowledge)
            .RequireAntiforgeryToken()
            .WithName("AcknowledgeAlert")
            .WithSummary("Acknowledges an open alert with a comment; the change is audited and pushed live.");
        return app;
    }

    internal static async Task<Ok<LimitsResponse>> GetLimits(CoreDbContext db, ILimitMetricSource metrics, CancellationToken ct)
    {
        var rules = await db.LimitRules.AsNoTracking().OrderBy(r => r.Type).ThenBy(r => r.Name).ToListAsync(ct);
        var measured = await metrics.MeasureAsync(ct);

        var dtos = rules.Select(rule =>
        {
            var observations = (measured.GetValueOrDefault(rule.Type) ?? [])
                .Select(o => new LimitObservationDto(o.ScopeKey, o.ScopeLabel, o.Value, LimitEvaluator.Status(rule, o.Value)))
                .OrderByDescending(o => o.Status)
                .ThenBy(o => rule.Direction == LimitDirection.AboveIsWorse ? -o.Value : o.Value)
                .ToList();
            var status = rule.Enabled && observations.Count > 0 ? observations[0].Status : LimitStatus.Ok;
            return new LimitRuleDto(
                rule.Id, rule.Type, rule.Name, rule.Unit, rule.Direction, rule.WarningThreshold, rule.BreachThreshold,
                rule.Enabled, status, observations.Count, [.. observations.Take(WorstScopes)]);
        });

        return TypedResults.Ok(new LimitsResponse([.. dtos]));
    }

    /// <param name="status">Open, Acknowledged or Resolved; omitted = every active alert.</param>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Rows per page, 1–200 (default 50).</param>
    internal static async Task<Results<Ok<AlertPageDto>, ValidationProblem>> GetAlerts(
        CoreDbContext db, CancellationToken ct, string? status = null, int page = 1, int pageSize = DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        AlertStatus? filter = null;
        if (status is not null)
        {
            if (Enum.TryParse<AlertStatus>(status, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
            {
                filter = parsed;
            }
            else
            {
                errors[nameof(status)] = [$"Must be one of: {string.Join(", ", Enum.GetNames<AlertStatus>())}."];
            }
        }

        if (page < 1)
        {
            errors[nameof(page)] = ["Must be 1 or greater."];
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors[nameof(pageSize)] = [$"Must be between 1 and {MaxPageSize}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var query = db.Alerts.AsNoTracking();
        query = filter is { } s ? query.Where(a => a.Status == s) : query.Where(a => a.Status != AlertStatus.Resolved);
        var total = await query.CountAsync(ct);
        var alerts = await query
            .OrderByDescending(a => a.UpdatedAt)
            .ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        var rules = await db.LimitRules.AsNoTracking().ToDictionaryAsync(r => r.Id, ct);

        return TypedResults.Ok(new AlertPageDto([.. alerts.Select(a => AlertDto.From(a, rules[a.RuleId]))], page, pageSize, total));
    }

    internal static async Task<Results<Ok<AlertDto>, NotFound, ValidationProblem, ProblemHttpResult>> Acknowledge(
        Guid id,
        AcknowledgeAlertRequest request,
        ClaimsPrincipal user,
        CoreDbContext db,
        ITenantContext tenant,
        IEventPublisher events,
        TimeProvider time,
        CancellationToken ct)
    {
        var comment = request.Comment?.Trim() ?? string.Empty;
        if (comment.Length is 0 or > Alert.MaxCommentLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["comment"] = [$"A comment of 1–{Alert.MaxCommentLength} characters is required."],
            });
        }

        if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Unknown user");
        }

        var alert = await db.Alerts.SingleOrDefaultAsync(a => a.Id == id, ct); // tenant filter: other tenants → 404
        if (alert is null)
        {
            return TypedResults.NotFound();
        }

        if (alert.Status != AlertStatus.Open)
        {
            return Conflict($"The alert is {alert.Status}; only an open alert can be acknowledged.");
        }

        var now = time.GetUtcNow();
        var transition = alert.Acknowledge(userId, comment, now);
        db.AuditEvents.Add(LimitEngine.ToAudit(transition, tenant.TenantId, now, $"ack-{Guid.CreateVersion7():N}"));
        try
        {
            await db.SaveChangesAsync(ct); // the state change and its audit event commit together
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("The alert changed while you were acknowledging it. Reload and try again.");
        }

        var rule = await db.LimitRules.AsNoTracking().SingleAsync(r => r.Id == alert.RuleId, ct);
        var dto = AlertDto.From(alert, rule);
        await events.PublishAsync(new AlertsChanged(tenant.TenantId, [dto]), ct);
        return TypedResults.Ok(dto);
    }

    private static ProblemHttpResult Conflict(string detail) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Alert cannot be acknowledged", detail: detail);
}
