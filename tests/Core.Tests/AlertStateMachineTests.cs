using Skarbnik.Core.Limits.Domain;
using Xunit;

namespace Skarbnik.Core.Tests;

/// <summary>SPEC F4 alert lifecycle Open → Acknowledged → Resolved: every transition, allowed or not.</summary>
public sealed class AlertStateMachineTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid User = Guid.NewGuid();
    private static readonly LimitRule Rule = LimitRule.Create(Guid.NewGuid(), LimitRuleType.CustomerConcentration, "share", 2_500, 3_500);

    private static Alert Open(AlertSeverity severity = AlertSeverity.Warning) =>
        Alert.Open(Rule, "customer-1", "Customer 1", severity, 3_000, T0).Alert;

    [Fact]
    public void Opening_records_who_what_and_when()
    {
        var t = Alert.Open(Rule, "customer-1", "Customer 1", AlertSeverity.Breach, 4_000, T0);

        Assert.Equal(AlertActions.Opened, t.Action);
        Assert.Null(t.Before);
        Assert.Null(t.ActorId); // the system opened it
        Assert.Equal((AlertStatus.Open, AlertSeverity.Breach, 4_000L), (t.Alert.Status, t.Alert.Severity, t.Alert.ObservedValue));
        Assert.Equal((Rule.Id, Rule.TenantId, T0), (t.Alert.RuleId, t.Alert.TenantId, t.Alert.OpenedAt));
    }

    [Fact]
    public void Same_severity_only_updates_the_value_and_is_not_a_transition()
    {
        var alert = Open();

        Assert.Null(alert.Apply(AlertSeverity.Warning, 3_100, "Customer 1 (renamed)", T0.AddMinutes(5)));
        Assert.Equal((3_100L, "Customer 1 (renamed)", AlertStatus.Open), (alert.ObservedValue, alert.ScopeLabel, alert.Status));
    }

    [Fact]
    public void Warning_to_breach_escalates()
    {
        var alert = Open();
        var t = alert.Apply(AlertSeverity.Breach, 3_600, "Customer 1", T0.AddMinutes(5))!;

        Assert.Equal(AlertActions.Escalated, t.Action);
        Assert.Equal(AlertSeverity.Warning, t.Before!.Severity);
        Assert.Equal((AlertSeverity.Breach, AlertStatus.Open), (alert.Severity, alert.Status));
    }

    [Fact]
    public void Breach_to_warning_deescalates_and_keeps_the_status()
    {
        var alert = Open(AlertSeverity.Breach);
        alert.Acknowledge(User, "Talking to the customer", T0.AddMinutes(1));
        var t = alert.Apply(AlertSeverity.Warning, 3_000, "Customer 1", T0.AddMinutes(5))!;

        Assert.Equal(AlertActions.Deescalated, t.Action);
        Assert.Equal((AlertSeverity.Warning, AlertStatus.Acknowledged), (alert.Severity, alert.Status));
    }

    [Fact]
    public void Escalation_reopens_an_acknowledged_alert()
    {
        var alert = Open();
        alert.Acknowledge(User, "Known, watching it", T0.AddMinutes(1));
        var t = alert.Apply(AlertSeverity.Breach, 3_600, "Customer 1", T0.AddMinutes(5))!;

        Assert.Equal(AlertActions.Escalated, t.Action);
        Assert.Equal(AlertStatus.Acknowledged, t.Before!.Status);
        Assert.Equal(AlertStatus.Open, alert.Status);
    }

    [Fact]
    public void Acknowledging_needs_a_comment_and_records_the_user()
    {
        var alert = Open();
        Assert.Throws<LimitRuleException>(() => alert.Acknowledge(User, "   ", T0));
        Assert.Throws<LimitRuleException>(() => alert.Acknowledge(User, new string('x', Alert.MaxCommentLength + 1), T0));

        var t = alert.Acknowledge(User, "  Agreed with the CFO  ", T0.AddMinutes(1));

        Assert.Equal((AlertActions.Acknowledged, User), (t.Action, t.ActorId));
        Assert.Equal((AlertStatus.Acknowledged, User, "Agreed with the CFO", T0.AddMinutes(1)),
            (alert.Status, alert.AcknowledgedBy, alert.AcknowledgementComment, alert.AcknowledgedAt));
    }

    [Fact]
    public void An_acknowledged_alert_cannot_be_acknowledged_again()
    {
        var alert = Open();
        alert.Acknowledge(User, "first", T0);
        Assert.Throws<LimitRuleException>(() => alert.Acknowledge(User, "second", T0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Open_or_acknowledged_alerts_resolve(bool acknowledged)
    {
        var alert = Open();
        if (acknowledged)
        {
            alert.Acknowledge(User, "ok", T0);
        }

        var t = alert.Apply(null, 2_000, "Customer 1", T0.AddHours(1))!;

        Assert.Equal(AlertActions.Resolved, t.Action);
        Assert.Equal((AlertStatus.Resolved, T0.AddHours(1), false), (alert.Status, alert.ResolvedAt, alert.IsActive));
    }

    [Fact]
    public void A_resolved_alert_is_final()
    {
        var alert = Open();
        alert.Resolve(T0);

        Assert.Throws<LimitRuleException>(() => alert.Apply(AlertSeverity.Breach, 4_000, "Customer 1", T0));
        Assert.Throws<LimitRuleException>(() => alert.Acknowledge(User, "late", T0));
        Assert.Throws<LimitRuleException>(() => alert.Resolve(T0));
    }
}
