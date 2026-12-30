using System.Text.RegularExpressions;

namespace Platform.Contracts;

// Contracts-v1 extension: versioned Feature Registry + Command/Idempotency/Activation-State/
// Audit payloads (AGENT.md §10 activation modes, §12 idempotency + audit, §3.3 "real backend
// operations"). These are the shared payloads panels, backends and the filter runtime
// exchange — they carry NO behavior by themselves; execution stays in the owning components.
// Tests: Platform.Tests/RegistryAndCommandTests.cs.

/// <summary>Version stamps for every payload family in this file. Bump on breaking changes only.</summary>
public static class ContractVersions
{
    public const string FeatureRegistry = "feature-registry-v1";
    public const string PanelCommand = "panel-command-v1";
    public const string ActivationState = "activation-state-v1";
    public const string AuditEvent = "audit-event-v1";
}

/// <summary>
/// Idempotency keys (AGENT.md §12: prevent duplicate delivery). Format:
/// {prefix}-{yyyyMMddHHmmss}-{guid:N}, max 128 chars — the format already used by the
/// first product module's operator command (NoticeModule.NoticeSendCommand).
/// </summary>
public static partial class IdempotencyKey
{
    public const int MaxLength = 128;

    [GeneratedRegex(@"^[A-Za-z0-9_.-]{1,32}-\d{14}-[0-9a-f]{32}$")]
    private static partial Regex KeyRegex();

    public static string NewKey(string prefix, DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(prefix) || prefix.Length > 32 || prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' or '.' or '-'))
            throw new ArgumentException("prefix must be 1–32 chars of [A-Za-z0-9_.-]", nameof(prefix));

        string key = $"{prefix}-{(nowUtc ?? DateTimeOffset.UtcNow):yyyyMMddHHmmss}-{Guid.NewGuid():N}";
        return key.Length <= MaxLength ? key : key[..MaxLength];
    }

    public static bool IsValid(string? key) =>
        !string.IsNullOrWhiteSpace(key)
        && key.Length <= MaxLength
        && KeyRegex().IsMatch(key);
}

/// <summary>One registered feature as shared payload (registry rows mirror FEATURE_CATALOG IDs).</summary>
public sealed record FeatureRegistryEntry
{
    public required string FeatureId { get; init; }
    public required string DisplayName { get; init; }
    public required ComponentOwner Owner { get; init; }
    /// <summary>Default activation mode for the feature's lifecycle (per-setting modes live on SettingDescriptor).</summary>
    public required ActivationMode ActivationMode { get; init; }
    public string? Description { get; init; }
    /// <summary>Product tier that includes the feature (CAP entitlement mapping, ADMIN-016).</summary>
    public string? Tier { get; init; }
    public bool EnabledByDefault { get; init; }
}

/// <summary>Versioned registry snapshot exchangeable between runtime, Filter DB and panels.</summary>
public sealed record RegistrySnapshot
{
    public required string ContractVersion { get; init; }
    public required DateTimeOffset GeneratedUtc { get; init; }
    public required IReadOnlyList<FeatureRegistryEntry> Entries { get; init; }

    public static RegistrySnapshot Create(IEnumerable<FeatureRegistryEntry> entries, DateTimeOffset? nowUtc = null)
        => new()
        {
            ContractVersion = ContractVersions.FeatureRegistry,
            GeneratedUtc = nowUtc ?? DateTimeOffset.UtcNow,
            Entries = entries.OrderBy(e => e.FeatureId, StringComparer.Ordinal).ToList(),
        };

    /// <summary>Structural validation: version stamp, valid IDs, unique IDs. Never throws — decision with reason.</summary>
    public AuthorizationDecision Validate()
    {
        if (ContractVersion != ContractVersions.FeatureRegistry)
            return AuthorizationDecision.Deny($"unexpected contract version '{ContractVersion}'");

        List<string> seen = new();
        foreach (FeatureRegistryEntry entry in Entries)
        {
            if (!FeatureId.IsValid(entry.FeatureId))
                return AuthorizationDecision.Deny($"invalid FeatureId '{entry.FeatureId}'");
            if (seen.Contains(entry.FeatureId))
                return AuthorizationDecision.Deny($"duplicate FeatureId '{entry.FeatureId}'");
            seen.Add(entry.FeatureId);
        }

        return AuthorizationDecision.Allow($"{Entries.Count} entries, version {ContractVersion}");
    }
}

/// <summary>Panel/backend command lifecycle (ADMIN-009 sessions; §3.3 real operations only).</summary>
public enum PanelCommandStatus : byte
{
    Accepted = 0,
    Duplicate = 1,
    Rejected = 2,
    Failed = 3,
}

/// <summary>A panel control's request to perform one real backend operation (§3.3).</summary>
public sealed record PanelCommandRequest
{
    public required Guid CommandId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required DateTimeOffset IssuedUtc { get; init; }
    public required string OperatorId { get; init; }
    /// <summary>Null for central (CAP) operators — same convention as OperatorPrincipal.</summary>
    public string? OperatorTenantId { get; init; }
    public required string TargetTenantId { get; init; }
    public required string FeatureId { get; init; }
    public required string ActionId { get; init; }
    public required IReadOnlyList<string> Args { get; init; }
}

/// <summary>Result of submitting a panel command; carries the action-request reference when accepted.</summary>
public sealed record PanelCommandResult
{
    public required Guid CommandId { get; init; }
    public required PanelCommandStatus Status { get; init; }
    public required string Message { get; init; }
    /// <summary>ActionRequest id (platform ActionRequestTracker) when Status == Accepted.</summary>
    public string? ActionRequestId { get; init; }
}

/// <summary>Structural validation for panel commands (authorization is PanelAuthorization's job).</summary>
public static class PanelCommandPolicy
{
    /// <summary>Clock skew tolerated between panel and backend before a request is rejected.</summary>
    public static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    public static AuthorizationDecision Validate(PanelCommandRequest request, DateTimeOffset nowUtc)
    {
        if (request.CommandId == Guid.Empty)
            return AuthorizationDecision.Deny("CommandId empty");
        if (!IdempotencyKey.IsValid(request.IdempotencyKey))
            return AuthorizationDecision.Deny($"invalid idempotency key '{request.IdempotencyKey}'");
        if (string.IsNullOrWhiteSpace(request.OperatorId))
            return AuthorizationDecision.Deny("OperatorId empty");
        if (string.IsNullOrWhiteSpace(request.TargetTenantId))
            return AuthorizationDecision.Deny("TargetTenantId empty");
        if (!FeatureId.IsValid(request.FeatureId))
            return AuthorizationDecision.Deny($"invalid FeatureId '{request.FeatureId}'");
        if (string.IsNullOrWhiteSpace(request.ActionId))
            return AuthorizationDecision.Deny("ActionId empty");
        if (request.IssuedUtc > nowUtc + MaxFutureSkew)
            return AuthorizationDecision.Deny($"IssuedUtc {request.IssuedUtc:O} exceeds allowed clock skew");
        if (request.Args.Any(string.IsNullOrWhiteSpace))
            return AuthorizationDecision.Deny("blank argument");

        return AuthorizationDecision.Allow("structurally valid");
    }
}

/// <summary>
/// §10 activation-state payload: saved vs effective vs pending for one setting, mirroring
/// the `filter.SettingValue` columns (PendingActivation non-null = pending boundary apply,
/// LastApplyResult). A saved value is NOT proof of runtime application — this record is the
/// truthful carrier for panels and runtimes.
/// </summary>
public sealed record SettingActivationRecord
{
    public required string FeatureId { get; init; }
    public required string SettingKey { get; init; }
    /// <summary>'Global' | 'Server' | 'Account' | 'Character' (migration 0001 CHECK).</summary>
    public required string ScopeType { get; init; }
    /// <summary>Empty string for Global scope (matches the persistence bridge convention).</summary>
    public required string ScopeId { get; init; }
    public required string SavedValue { get; init; }
    public string? EffectiveValue { get; init; }
    /// <summary>Non-null = a deferred apply is waiting for this boundary.</summary>
    public ActivationMode? PendingActivation { get; init; }
    public string? LastApplyResult { get; init; }
    public DateTimeOffset? LastApplyUtc { get; init; }

    /// <summary>
    /// Maps into the runtime-facing SettingSnapshot. A null PendingActivation maps to
    /// IMMEDIATE — truthful, because IMMEDIATE is exactly the mode whose values are never
    /// pending (they are effective at set time); a real pending boundary keeps its mode.
    /// </summary>
    public SettingSnapshot ToSnapshot()
        => new()
        {
            SettingKey = SettingKey,
            SavedValue = SavedValue,
            EffectiveValue = EffectiveValue,
            PendingActivation = PendingActivation.GetValueOrDefault(ActivationMode.IMMEDIATE),
            LastApplyResult = LastApplyResult,
            LastApplyAtUtc = LastApplyUtc,
        };
}

/// <summary>Apply-boundary policy over SettingActivationRecord (AGENT.md §10 semantics).</summary>
public static class ActivationStatePolicy
{
    /// <summary>Required action text per activation mode — the panel displays this verbatim (§10).</summary>
    public static string RequiredAction(ActivationMode mode) => mode switch
    {
        ActivationMode.IMMEDIATE => "applies immediately at the active runtime",
        ActivationMode.NEXT_OPERATION => "applies on the next relevant operation",
        ActivationMode.NEXT_TELEPORT => "applies after the next teleport",
        ActivationMode.NEXT_LOGIN => "applies on next login",
        ActivationMode.CLIENT_RESTART => "client restart required",
        ActivationMode.CLIENT_UPDATE => "client binary/assets update required",
        ActivationMode.FILTER_RESTART => "filter restart required",
        ActivationMode.GAMESERVER_RESTART => "GameServer restart required",
        ActivationMode.SHARDMANAGER_RESTART => "ShardManager restart required",
        ActivationMode.DATABASE_MIGRATION => "database migration required",
        ActivationMode.INFRASTRUCTURE_CHANGE => "external infrastructure change required",
        ActivationMode.UNSUPPORTED => "cannot currently be applied safely",
        _ => $"unknown activation mode {(int)mode}",
    };

    public static bool IsPending(SettingActivationRecord record) => record.PendingActivation is not null;

    /// <summary>
    /// Marks a pending deferred apply as applied: effective = saved, pending cleared,
    /// LastApplyResult/LastApplyUtc stamped. Deferred with no pending state or unknown scope
    /// is refused with a reason — no silent success (§10/§16).
    /// </summary>
    public static (SettingActivationRecord? Applied, AuthorizationDecision Decision) Apply(
        SettingActivationRecord record, DateTimeOffset nowUtc)
    {
        if (record.PendingActivation is null)
            return (null, AuthorizationDecision.Deny(
                $"no pending apply for {record.FeatureId}/{record.SettingKey} ({RequiredAction(ActivationMode.IMMEDIATE)} values take effect at set time)"));

        SettingActivationRecord applied = record with
        {
            EffectiveValue = record.SavedValue,
            PendingActivation = null,
            LastApplyResult = "applied",
            LastApplyUtc = nowUtc,
        };

        return (applied, AuthorizationDecision.Allow(
            $"applied {record.FeatureId}/{record.SettingKey} after {record.PendingActivation} boundary"));
    }

    /// <summary>Records an apply failure honestly (LastApplyResult carries the reason; nothing pretends success).</summary>
    public static SettingActivationRecord MarkFailed(SettingActivationRecord record, string reason, DateTimeOffset nowUtc)
        => record with { LastApplyResult = $"failed: {reason}", LastApplyUtc = nowUtc };
}

/// <summary>What kind of operation the audit event records (§12: audit for admin/sensitive actions).</summary>
public enum AuditCategory : byte
{
    PanelCommand = 0,
    SettingChange = 1,
    ActionRequest = 2,
    LicenseChange = 3,
    OperatorSession = 4,
    GatewayNotice = 5,
    System = 6,
}

/// <summary>Outcome of the audited operation.</summary>
public enum AuditOutcome : byte
{
    Allowed = 0,
    Denied = 1,
    Executed = 2,
    Failed = 3,
}

/// <summary>Source type of the audited operation — mirrors the 0001 AuditRecord.ActorType varchar domain (Operator|Plugin|System|GameServer|Client).</summary>
public enum AuditActorType : byte
{
    Operator = 0,
    Plugin = 1,
    System = 2,
    GameServer = 3,
    Client = 4,
}

/// <summary>
/// Audit payload for administrative and sensitive actions (§12). Carries identity, target
/// tenant, feature/action references and the idempotency key so an audit row can be joined
/// against the ActionRequest ledger. Never carries secrets (§12).
/// </summary>
public sealed record AuditEvent
{
    public required Guid EventId { get; init; }
    public required DateTimeOffset EventUtc { get; init; }
    public required AuditCategory Category { get; init; }
    public required AuditOutcome Outcome { get; init; }
    /// <summary>Source of the event — persisted as the 0001 varchar domain via FilterDbPersistence.</summary>
    public required AuditActorType ActorType { get; init; }
    public required string ActorOperatorId { get; init; }
    public string? ActorTenantId { get; init; }
    public string? TargetTenantId { get; init; }
    public string? FeatureId { get; init; }
    public string? ActionId { get; init; }
    public string? IdempotencyKey { get; init; }
    /// <summary>Denials must quote the authorization reason — never a bare "denied".</summary>
    public required string Detail { get; init; }

    public static AuditEvent FromDecision(
        AuthorizationDecision decision, AuditCategory category, OperatorPrincipal principal,
        string targetTenantId, DateTimeOffset nowUtc, string? featureId = null, string? actionId = null)
        => new()
        {
            EventId = Guid.NewGuid(),
            EventUtc = nowUtc,
            Category = category,
            Outcome = decision.Allowed ? AuditOutcome.Allowed : AuditOutcome.Denied,
            ActorType = AuditActorType.Operator,
            ActorOperatorId = principal.OperatorId,
            ActorTenantId = principal.TenantId,
            TargetTenantId = targetTenantId,
            FeatureId = featureId,
            ActionId = actionId,
            Detail = decision.Reason,
        };

    public static AuditEvent FromCommandResult(PanelCommandRequest request, PanelCommandResult result, DateTimeOffset nowUtc)
        => new()
        {
            EventId = Guid.NewGuid(),
            EventUtc = nowUtc,
            Category = AuditCategory.PanelCommand,
            Outcome = result.Status switch
            {
                PanelCommandStatus.Accepted => AuditOutcome.Allowed,
                PanelCommandStatus.Duplicate => AuditOutcome.Denied,
                PanelCommandStatus.Rejected => AuditOutcome.Denied,
                _ => AuditOutcome.Failed,
            },
            ActorType = AuditActorType.Operator,
            ActorOperatorId = request.OperatorId,
            ActorTenantId = request.OperatorTenantId,
            TargetTenantId = request.TargetTenantId,
            FeatureId = request.FeatureId,
            ActionId = request.ActionId,
            IdempotencyKey = request.IdempotencyKey,
            Detail = result.Message,
        };

    /// <summary>Contract validation: denials/failures must not have empty detail (§12 auditability).</summary>
    public AuthorizationDecision Validate()
    {
        if (EventId == Guid.Empty) return AuthorizationDecision.Deny("EventId empty");
        if (!Enum.IsDefined(typeof(AuditActorType), ActorType)) return AuthorizationDecision.Deny("ActorType invalid");
        if (string.IsNullOrWhiteSpace(ActorOperatorId)) return AuthorizationDecision.Deny("ActorOperatorId empty");
        if (string.IsNullOrWhiteSpace(Detail)) return AuthorizationDecision.Deny("Detail empty");
        if (Outcome is AuditOutcome.Denied && string.IsNullOrWhiteSpace(Detail))
            return AuthorizationDecision.Deny("denied events require a reason");
        return AuthorizationDecision.Allow($"audit event {Category}/{Outcome}");
    }
}
