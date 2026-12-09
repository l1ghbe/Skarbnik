using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Audit;

/// <summary>
/// Append-only audit record (SPEC F7). The application database role may only insert and read these rows;
/// the migrator revokes UPDATE and DELETE.
/// </summary>
public sealed class AuditEvent : ITenantScoped
{
    private AuditEvent()
    {
        Action = string.Empty;
        EntityType = string.Empty;
        EntityId = string.Empty;
        CorrelationId = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    /// <summary>The user who acted; null for the system (scheduled evaluation).</summary>
    public Guid? ActorId { get; private set; }

    public string Action { get; private set; }

    public string EntityType { get; private set; }

    public string EntityId { get; private set; }

    /// <summary>JSON of the entity before the change, if it existed.</summary>
    public string? Before { get; private set; }

    /// <summary>JSON of the entity after the change.</summary>
    public string? After { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public string CorrelationId { get; private set; }

    public static AuditEvent Create(
        Guid tenantId, Guid? actorId, string action, string entityType, string entityId,
        string? before, string? after, DateTimeOffset occurredAt, string correlationId) => new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            ActorId = actorId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Before = before,
            After = after,
            OccurredAt = occurredAt,
            CorrelationId = correlationId,
        };
}
