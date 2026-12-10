using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Skarbnik.Core.Diagnostics;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Tenancy;
using Xunit;

namespace Skarbnik.Core.Tests;

/// <summary>The engine end to end on EF in memory: dedupe, transitions, audit, tenant isolation.</summary>
public sealed class LimitEngineTests : IDisposable
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private readonly string _database = Guid.NewGuid().ToString();
    private readonly FakeMetrics _metrics = new();
    private readonly RecordingPublisher _events = new();
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
    private readonly CoreDbContext _db;
    private readonly LimitRule _share;
    private readonly LimitRule _cash;

    public LimitEngineTests()
    {
        _db = Context(Tenant);
        _share = LimitRule.Create(Tenant, LimitRuleType.CustomerConcentration, "share", 2_500, 3_500);
        _cash = LimitRule.Create(Tenant, LimitRuleType.MinForecastCash, "cash", 150_000_000, 100_000_000);
        _db.LimitRules.AddRange(_share, _cash);
        _db.SaveChanges();
    }

    private CoreDbContext Context(Guid tenant) =>
        new(new DbContextOptionsBuilder<CoreDbContext>().UseInMemoryDatabase(_database).Options, new FixedTenantContext(tenant));

    private async Task<EvaluationSummary> Evaluate()
    {
        _time.Advance(TimeSpan.FromMinutes(5));
        await using var db = Context(Tenant);
        return await new LimitEngine(db, _metrics, new FixedTenantContext(Tenant), _events, _time, NullLogger<LimitEngine>.Instance)
            .EvaluateAsync(TestContext.Current.CancellationToken);
    }

    private List<Alert> Alerts() => [.. Context(Tenant).Alerts.AsNoTracking().OrderBy(a => a.ScopeKey)];

    private List<string> AuditActions() => [.. Context(Tenant).AuditEvents.AsNoTracking().OrderBy(e => e.OccurredAt).Select(e => e.Action)];

    [Fact]
    public async Task Opens_one_alert_per_rule_and_scope_beyond_a_threshold()
    {
        _metrics.Share("anchor", 4_000).Share("small", 1_000).Cash(125_000_000);

        var summary = await Evaluate();

        var alerts = Alerts();
        Assert.Equal(2, alerts.Count);
        Assert.Contains(alerts, a => a.ScopeKey == "anchor" && a.Severity == AlertSeverity.Breach && a.RuleId == _share.Id);
        Assert.Contains(alerts, a => a.ScopeKey == LimitScopes.Company && a.Severity == AlertSeverity.Warning && a.RuleId == _cash.Id);
        Assert.Equal([AlertActions.Opened, AlertActions.Opened], AuditActions());
        Assert.Equal((2, 3, 2, 2), (summary.Rules, summary.Observations, summary.Transitions, summary.ActiveAlerts));
    }

    [Fact]
    public async Task A_repeated_breach_updates_the_alert_instead_of_opening_a_duplicate()
    {
        _metrics.Share("anchor", 4_000);
        await Evaluate();
        _metrics.Share("anchor", 4_200);
        await Evaluate();

        var alert = Assert.Single(Alerts());
        Assert.Equal(4_200, alert.ObservedValue);
        Assert.Equal([AlertActions.Opened], AuditActions()); // a value change alone is not audited
    }

    [Fact]
    public async Task Full_lifecycle_writes_an_audit_event_for_every_transition()
    {
        _metrics.Share("anchor", 3_000);
        await Evaluate();                     // Opened (warning)
        _metrics.Share("anchor", 3_600);
        await Evaluate();                     // Escalated
        _metrics.Share("anchor", 3_300);
        await Evaluate();                     // Deescalated (33.00% ≤ 33.25%)
        _metrics.Share("anchor", 2_400);
        await Evaluate();                     // still a warning: within the 5% margin
        _metrics.Share("anchor", 2_300);
        await Evaluate();                     // Resolved
        _metrics.Share("anchor", 2_600);
        await Evaluate();                     // a new alert, the old one stays resolved

        Assert.Equal(
            [AlertActions.Opened, AlertActions.Escalated, AlertActions.Deescalated, AlertActions.Resolved, AlertActions.Opened],
            AuditActions());
        var alerts = Context(Tenant).Alerts.AsNoTracking().OrderBy(a => a.OpenedAt).ToList();
        Assert.Equal([AlertStatus.Resolved, AlertStatus.Open], alerts.Select(a => a.Status));
    }

    [Fact]
    public async Task Audit_events_carry_before_after_and_the_trace_id_of_the_run()
    {
        using var listener = ListenToSkarbnikSpans();
        _metrics.Share("anchor", 3_000);
        await Evaluate();
        _metrics.Share("anchor", 3_600);
        string traceId;
        using (var run = Tracing.StartJob("limits.evaluate", Tenant)) // what LimitsWorker does for every run
        {
            Assert.NotNull(run);
            traceId = run.TraceId.ToHexString();
            await Evaluate();
        }

        var escalated = Context(Tenant).AuditEvents.AsNoTracking().Single(e => e.Action == AlertActions.Escalated);
        Assert.Equal((nameof(Alert), Tenant, (Guid?)null), (escalated.EntityType, escalated.TenantId, escalated.ActorId));
        Assert.Equal(traceId, escalated.CorrelationId); // the audit event leads to the trace of the run that wrote it
        Assert.Equal("Warning", JsonDocument.Parse(escalated.Before!).RootElement.GetProperty("severity").GetString());
        Assert.Equal("Breach", JsonDocument.Parse(escalated.After!).RootElement.GetProperty("severity").GetString());
        Assert.Equal(_time.GetUtcNow(), escalated.OccurredAt);
    }

    [Fact]
    public async Task Without_tracing_the_correlation_id_is_still_a_trace_shaped_id()
    {
        _metrics.Share("anchor", 3_000);
        await Evaluate();

        var opened = Context(Tenant).AuditEvents.AsNoTracking().Single(e => e.Action == AlertActions.Opened);
        Assert.Matches("^[0-9a-f]{32}$", opened.CorrelationId);
    }

    private static ActivityListener ListenToSkarbnikSpans()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Tracing.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    [Fact]
    public async Task Committed_changes_are_published_for_live_pushes_and_nothing_else()
    {
        _metrics.Share("anchor", 4_000);
        await Evaluate();
        await Evaluate(); // no change → no event

        var published = Assert.Single(_events.Published.OfType<AlertsChanged>());
        var alert = Assert.Single(published.Alerts);
        Assert.Equal((Tenant, "anchor", AlertSeverity.Breach, LimitRuleType.CustomerConcentration, 3_500L),
            (published.TenantId, alert.ScopeKey, alert.Severity, alert.RuleType, alert.BreachThreshold));
    }

    [Fact]
    public async Task A_scope_that_is_no_longer_measured_resolves()
    {
        _metrics.Share("anchor", 4_000);
        await Evaluate();
        _metrics.Clear();
        await Evaluate();

        Assert.Equal(AlertStatus.Resolved, Assert.Single(Alerts()).Status);
    }

    [Fact]
    public async Task Disabling_a_rule_resolves_its_alerts()
    {
        _metrics.Share("anchor", 4_000);
        await Evaluate();
        await using (var db = Context(Tenant))
        {
            var rule = await db.LimitRules.SingleAsync(r => r.Id == _share.Id, TestContext.Current.CancellationToken);
            rule.Change(rule.Name, rule.WarningThreshold, rule.BreachThreshold, enabled: false);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await Evaluate();

        Assert.Equal(AlertStatus.Resolved, Assert.Single(Alerts()).Status);
        Assert.Equal(AlertActions.Resolved, AuditActions()[^1]);
    }

    [Fact]
    public async Task Another_tenant_sees_none_of_it()
    {
        _metrics.Share("anchor", 4_000);
        await Evaluate();

        await using var other = Context(Guid.NewGuid());
        Assert.Empty(other.LimitRules);
        Assert.Empty(other.Alerts);
        Assert.Empty(other.AuditEvents);
    }

    public void Dispose() => _db.Dispose();

    private sealed class RecordingPublisher : IEventPublisher
    {
        public List<object> Published { get; } = [];

        public Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct)
            where TEvent : notnull
        {
            Published.Add(@event);
            return Task.CompletedTask;
        }
    }

    /// <summary>A clock the test moves by hand (no extra package for one method).</summary>
    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public void Advance(TimeSpan by) => _now += by;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class FakeMetrics : ILimitMetricSource
    {
        private readonly List<MetricObservation> _shares = [];
        private long? _cash;

        public FakeMetrics Share(string customer, long basisPoints)
        {
            _shares.RemoveAll(s => s.ScopeKey == customer);
            _shares.Add(new MetricObservation(customer, customer, basisPoints));
            return this;
        }

        public FakeMetrics Cash(long grosze)
        {
            _cash = grosze;
            return this;
        }

        public void Clear()
        {
            _shares.Clear();
            _cash = null;
        }

        public Task<IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>>> MeasureAsync(CancellationToken ct)
        {
            var result = new Dictionary<LimitRuleType, IReadOnlyList<MetricObservation>>
            {
                [LimitRuleType.CustomerConcentration] = [.. _shares],
            };
            if (_cash is { } cash)
            {
                result[LimitRuleType.MinForecastCash] = [new MetricObservation(LimitScopes.Company, "Company", cash)];
            }

            return Task.FromResult<IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>>>(result);
        }
    }
}
