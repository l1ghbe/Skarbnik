namespace Skarbnik.Core.Security;

/// <summary>Authorization policy names (SPEC §3, §11). Every endpoint names one; definitions live in the host.</summary>
public static class Policies
{
    /// <summary>Read dashboards, invoices, exposure — every role, including the demo Viewer.</summary>
    public const string RiskRead = "RiskRead";
}
