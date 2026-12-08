using Skarbnik.Core.Tenancy;

namespace Skarbnik.Corporate.Domain;

/// <summary>
/// A monthly fixed payment such as payroll or rent (SPEC §5.2, §6.1).
/// Paid on <see cref="DayOfMonth"/> each month; days are limited to 1–28 so every month has that day.
/// </summary>
public sealed class RecurringOutflow : ITenantScoped
{
    public required Guid Id { get; init; }
    public required Guid TenantId { get; init; }
    public required string Name { get; init; }
    public required Currency Currency { get; init; }
    public required long AmountMinor { get; init; }
    public required int DayOfMonth { get; init; }
}
