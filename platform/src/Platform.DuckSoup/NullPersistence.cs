using Platform.Contracts;

namespace Platform.DuckSoup;

/// <summary>
/// Default persistence: none. State stays volatile and callers must report that honestly
/// (AGENT.md §10/§12) — nothing is ever presented as persisted when it is not.
/// A real implementation (FilterDbPersistence in Platform.Database) is injected by the
/// staging host once MSSQL is available (blocker B-2).
/// </summary>
public sealed class NullPersistence : IPersistence
{
    public static NullPersistence Instance { get; } = new();

    private NullPersistence()
    {
    }

    public bool IsAvailable => false;

    public Task<PersistenceOutcome> SaveSettingSnapshotAsync(SettingDescriptor descriptor, SettingSnapshot snapshot, string scopeType, string scopeId, CancellationToken cancellationToken)
    {
        return Task.FromResult(PersistenceOutcome.Skip("persistence not configured"));
    }

    public Task<PersistenceOutcome> SaveAuditEventAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        return Task.FromResult(PersistenceOutcome.Skip("persistence not configured"));
    }

    public Task<PersistenceOutcome> SaveActionRequestAsync(ActionRequestSnapshot request, CancellationToken cancellationToken)
    {
        return Task.FromResult(PersistenceOutcome.Skip("persistence not configured"));
    }
}
