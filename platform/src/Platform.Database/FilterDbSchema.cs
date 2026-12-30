namespace Platform.Database;

/// <summary>
/// Versioned schema contract for the product-owned Filter DB — the single source of object
/// names the SQL builders may reference. Mirrors migrations/0001 + 0002 (ADDITIVE only;
/// original game databases are never touched — AGENT.md §3.2). Consistency between this
/// contract and the migration files is enforced by tests (schema-drift guard), not trust.
/// </summary>
public static class FilterDbSchema
{
    public const string SchemaVersion = "filter-schema-v2"; // v1 = 0001, v2 = 0002 (audit context columns)
    public const string PlatformSchema = "platform";
    public const string FilterSchema = "filter";

    public const string TableFeatureDefinition = "filter.FeatureDefinition";
    public const string TableSettingDefinition = "filter.SettingDefinition";
    public const string TableSettingValue = "filter.SettingValue";
    public const string TableActionRequest = "filter.ActionRequest";
    public const string TableAuditRecord = "filter.AuditRecord";
    public const string TableMigrationJournal = "platform.__SchemaMigration";

    /// <summary>AuditRecord columns: base set from 0001 + context columns from 0002.</summary>
    public static readonly string[] AuditRecordColumns =
    {
        "AuditId", "ActorType", "ActorId", "Action", "TargetType", "TargetId", "Detail", "CreatedAtUtc",
        "Category", "Outcome", "ActorTenantId", "TargetTenantId", "FeatureId", "IdempotencyKey",
    };

    /// <summary>SettingValue columns (0001). PendingActivation non-null = boundary apply pending (§10).</summary>
    public static readonly string[] SettingValueColumns =
    {
        "SettingValueId", "SettingId", "ScopeType", "ScopeId", "SavedValue", "EffectiveValue",
        "PendingActivation", "LastApplyResult", "LastApplyAtUtc", "SavedAtUtc",
    };

    /// <summary>ActionRequest columns (0001): idempotency-keyed ledger with retry/dead-letter (§12).</summary>
    public static readonly string[] ActionRequestColumns =
    {
        "RequestId", "IdempotencyKey", "ActionId", "PrincipalId", "Payload", "Status",
        "ResultCode", "RetryCount", "CreatedAtUtc", "ProcessedAtUtc", "DeadLetterReason",
    };

    /// <summary>Legal AuditRecord.ActorType values (0001 CHECK domain, varchar).</summary>
    public static readonly string[] AuditActorTypes =
    {
        "Operator", "Plugin", "System", "GameServer", "Client",
    };
}
