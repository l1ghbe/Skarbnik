using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Limits.Domain;

/// <summary>Rule types (SPEC F4). P1 types (NetFxExposure, OverdueReceivables) are added when they are built.</summary>
public enum LimitRuleType
{
    /// <summary>Share of trailing-12-month revenue of one customer, in basis points; above the limit is worse.</summary>
    CustomerConcentration,

    /// <summary>Lowest closing balance of the 13-week forecast, in PLN minor units; below the limit is worse.</summary>
    MinForecastCash,
}

/// <summary>Unit of observed values and thresholds. Integers only (AGENTS: money is <c>long</c> minor units).</summary>
public enum LimitUnit
{
    /// <summary>1/100 of a percent: 4000 = 40.00%.</summary>
    BasisPoints,

    /// <summary>Grosze: 100 = 1.00 PLN.</summary>
    PlnMinor,
}

public enum LimitDirection
{
    AboveIsWorse,
    BelowIsWorse,
}

/// <summary>Scope keys that are not an entity id.</summary>
public static class LimitScopes
{
    /// <summary>Company-wide rules (MinForecastCash, SPEC §6.1).</summary>
    public const string Company = "company";
}

/// <summary>
/// A limit with a warning and a breach threshold (SPEC §5.1). Unit and direction follow from the type,
/// so a stored rule can never compare cash in grosze against a percentage.
/// </summary>
public sealed class LimitRule : ITenantScoped
{
    private LimitRule()
    {
        Name = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public LimitRuleType Type { get; private set; }

    public string Name { get; private set; }

    public long WarningThreshold { get; private set; }

    public long BreachThreshold { get; private set; }

    public bool Enabled { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL <c>xmin</c>), for edits in step 2.5.</summary>
    public uint Version { get; private set; }

    public LimitUnit Unit => UnitOf(Type);

    public LimitDirection Direction => DirectionOf(Type);

    public static LimitUnit UnitOf(LimitRuleType type) => type switch
    {
        LimitRuleType.CustomerConcentration => LimitUnit.BasisPoints,
        LimitRuleType.MinForecastCash => LimitUnit.PlnMinor,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static LimitDirection DirectionOf(LimitRuleType type) => type switch
    {
        LimitRuleType.CustomerConcentration => LimitDirection.AboveIsWorse,
        LimitRuleType.MinForecastCash => LimitDirection.BelowIsWorse,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static LimitRule Create(
        Guid tenantId, LimitRuleType type, string name, long warningThreshold, long breachThreshold, bool enabled = true)
    {
        var rule = new LimitRule { Id = Guid.CreateVersion7(), TenantId = tenantId, Type = type, Enabled = enabled };
        rule.Change(name, warningThreshold, breachThreshold, enabled);
        return rule;
    }

    /// <summary>Validates and applies new settings; the warning level must come before the breach level.</summary>
    public void Change(string name, long warningThreshold, long breachThreshold, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
        {
            throw new LimitRuleException("A rule needs a name of at most 100 characters.");
        }

        if (warningThreshold <= 0 || breachThreshold <= 0)
        {
            throw new LimitRuleException("Thresholds must be positive.");
        }

        if (Unit == LimitUnit.BasisPoints && (warningThreshold > 10_000 || breachThreshold > 10_000))
        {
            throw new LimitRuleException("A share cannot exceed 100% (10 000 basis points).");
        }

        var ordered = Direction == LimitDirection.AboveIsWorse
            ? warningThreshold <= breachThreshold
            : warningThreshold >= breachThreshold;
        if (!ordered)
        {
            throw new LimitRuleException(Direction == LimitDirection.AboveIsWorse
                ? "The warning threshold must not be above the breach threshold."
                : "The warning threshold must not be below the breach threshold.");
        }

        Name = name.Trim();
        WarningThreshold = warningThreshold;
        BreachThreshold = breachThreshold;
        Enabled = enabled;
    }
}

/// <summary>A rule or alert change that the domain does not allow; endpoints turn it into a 400/409.</summary>
public sealed class LimitRuleException(string message) : Exception(message);
