namespace Skarbnik.Core.Security;

/// <summary>Authorization policy names (SPEC §3, §11). Every endpoint names one; definitions live in the host.</summary>
public static class Policies
{
    /// <summary>Read dashboards, invoices, exposure — every role, including the demo Viewer.</summary>
    public const string RiskRead = "RiskRead";

    /// <summary>Acknowledge and resolve alerts — Executive and Analyst (SPEC §3).</summary>
    public const string AlertsAcknowledge = "AlertsAcknowledge";

    /// <summary>Change limit rules — Executive only.</summary>
    public const string LimitsManage = "LimitsManage";

    /// <summary>Import data — Executive only.</summary>
    public const string Import = "Import";
}

/// <summary>Roles (SPEC §3). Public demo accounts are always <see cref="Viewer"/>.</summary>
public static class Roles
{
    public const string Executive = "Executive";
    public const string Analyst = "Analyst";
    public const string Viewer = "Viewer";

    public static readonly IReadOnlyList<string> All = [Executive, Analyst, Viewer];

    /// <summary>Roles that may change anything at all (acknowledge alerts at minimum).</summary>
    public static readonly IReadOnlyList<string> Writers = [Executive, Analyst];
}

/// <summary>Claims Skarbnik adds to the signed-in user.</summary>
public static class SkarbnikClaims
{
    public const string TenantId = "skarbnik:tenant";
    public const string DisplayName = "skarbnik:name";
}
