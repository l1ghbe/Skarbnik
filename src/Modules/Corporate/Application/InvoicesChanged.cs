namespace Skarbnik.Corporate.Application;

/// <summary>
/// Invoices (and with them cash) changed for a tenant; published after the change is committed (SPEC §7.3 step 1).
/// <paramref name="Source"/> says where it came from, e.g. <see cref="DemoGeneratorSource"/> — the UI labels those.
/// </summary>
public sealed record InvoicesChanged(
    Guid TenantId,
    IReadOnlyList<Guid> Added,
    IReadOnlyList<Guid> Updated,
    string Source,
    string Description,
    DateTimeOffset OccurredAt)
{
    public const string DemoGeneratorSource = "demo-generator";
}
