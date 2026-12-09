namespace Skarbnik.Core.Limits.Domain;

public enum LimitStatus
{
    Ok,
    Warning,
    Breach,
}

public enum AlertSeverity
{
    Warning,
    Breach,
}

/// <summary>
/// Compares an observed value with a rule (SPEC F4). Pure functions; the alert state machine uses
/// <see cref="Target"/> so that alerts do not flap on tiny moves around a threshold.
/// </summary>
public static class LimitEvaluator
{
    /// <summary>SPEC F4 default: a level is left only when the metric is back by 5% of that threshold.</summary>
    public const decimal DefaultHysteresis = 0.05m;

    /// <summary>Raw status, no memory: strictly beyond a threshold ("&gt; X%", "&lt; X PLN") counts.</summary>
    public static LimitStatus Status(LimitRule rule, long observed)
    {
        if (Beyond(rule.Direction, observed, rule.BreachThreshold))
        {
            return LimitStatus.Breach;
        }

        return Beyond(rule.Direction, observed, rule.WarningThreshold) ? LimitStatus.Warning : LimitStatus.Ok;
    }

    /// <summary>
    /// The severity an alert should have now, given the severity it has (null = no active alert).
    /// Entering a level needs only the raw threshold; leaving it needs the hysteresis margin as well.
    /// Returns null when no alert should be active.
    /// </summary>
    public static AlertSeverity? Target(
        LimitRule rule, long observed, AlertSeverity? current, decimal hysteresis = DefaultHysteresis)
    {
        var status = Status(rule, observed);
        if (status == LimitStatus.Breach)
        {
            return AlertSeverity.Breach;
        }

        if (current == AlertSeverity.Breach && !Cleared(rule.Direction, observed, rule.BreachThreshold, hysteresis))
        {
            return AlertSeverity.Breach;
        }

        if (status == LimitStatus.Warning)
        {
            return AlertSeverity.Warning;
        }

        // Status is Ok here: an active alert stays until the metric is clear of the warning level.
        return current is not null && !Cleared(rule.Direction, observed, rule.WarningThreshold, hysteresis)
            ? AlertSeverity.Warning
            : null;
    }

    /// <summary>The value the metric has to reach to leave a level: threshold ∓ margin, rounded half to even.</summary>
    public static long ClearLevel(LimitDirection direction, long threshold, decimal hysteresis = DefaultHysteresis)
    {
        var margin = (long)decimal.Round(threshold * hysteresis, 0, MidpointRounding.ToEven);
        return direction == LimitDirection.AboveIsWorse ? threshold - margin : threshold + margin;
    }

    private static bool Beyond(LimitDirection direction, long observed, long threshold) =>
        direction == LimitDirection.AboveIsWorse ? observed > threshold : observed < threshold;

    private static bool Cleared(LimitDirection direction, long observed, long threshold, decimal hysteresis)
    {
        var level = ClearLevel(direction, threshold, hysteresis);
        return direction == LimitDirection.AboveIsWorse ? observed <= level : observed >= level;
    }
}
