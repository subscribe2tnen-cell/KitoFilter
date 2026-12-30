namespace Platform.Contracts;

/// <summary>
/// Persistence seam between the filter runtime (feature modules) and the product Filter DB.
/// Implementations must use static, parameterized SQL only (AGENT.md §12): client input never
/// reaches SQL text. When no implementation is configured, callers keep state in memory and
/// report it honestly (volatile state is never presented as persisted).
/// </summary>
public interface IPersistence
{
    /// <summary>False when no backing store is configured; callers must keep state in memory and say so.</summary>
    bool IsAvailable { get; }

    /// <summary>Upserts feature definition + setting definition + the current setting snapshot.</summary>
    Task<PersistenceOutcome> SaveSettingSnapshotAsync(SettingDescriptor descriptor, SettingSnapshot snapshot, string scopeType, string scopeId, CancellationToken cancellationToken);

    /// <summary>Upserts one action request (IdempotencyKey is the natural key).</summary>
    Task<PersistenceOutcome> SaveActionRequestAsync(ActionRequestSnapshot request, CancellationToken cancellationToken);

    /// <summary>Appends one audit event row (audit-event-v1). Denials and failures are audited too (§12).</summary>
    Task<PersistenceOutcome> SaveAuditEventAsync(AuditEvent auditEvent, CancellationToken cancellationToken);
}

/// <summary>Outcome of one persistence operation — a save is only ever reported when it really happened.</summary>
public sealed record PersistenceOutcome(bool Succeeded, string? Error = null, bool Skipped = false)
{
    public static PersistenceOutcome Ok() => new(true);
    public static PersistenceOutcome Skip(string reason) => new(false, reason, Skipped: true);
    public static PersistenceOutcome Fail(string error) => new(false, error);
}

/// <summary>Storage-shape projection of an action request (no lifecycle logic).</summary>
public sealed record ActionRequestSnapshot(
    Guid RequestId,
    string IdempotencyKey,
    string ActionId,
    string PrincipalId,
    string[] Args,
    ActionRequestStatus Status,
    int RetryCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ProcessedAtUtc,
    string? DeadLetterReason);
