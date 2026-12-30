// Filter DB persistence for the runtime seam (Platform.Contracts.IPersistence).
// Honesty notes: compile-verified only in this environment; live execution requires a staging
// SQL Server (blocker B-2). All statements are static constants with parameterized values —
// no caller-supplied text is ever concatenated into SQL (AGENT.md §12).

using Microsoft.Data.SqlClient;
using Platform.Contracts;

namespace Platform.Database;

public sealed class FilterDbPersistence : IPersistence
{
    private readonly string _connectionString;

    public FilterDbPersistence(string connectionString)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
    }

    public bool IsAvailable => true;

    // ---- static SQL (filter schema from migrations/0001_initial_filter_db.sql) ----

    public static string FeatureInsertSql { get; } =
        "IF NOT EXISTS (SELECT 1 FROM filter.FeatureDefinition WHERE FeatureId = @FeatureId) " +
        "INSERT INTO filter.FeatureDefinition (FeatureId, Name, Domain, Description, IsEnabled, ActivationMode) " +
        "VALUES (@FeatureId, @FeatureName, @Domain, @Description, 0, 11);";

    public static string SettingDefinitionInsertSql { get; } =
        "IF NOT EXISTS (SELECT 1 FROM filter.SettingDefinition WHERE FeatureId = @FeatureId AND SettingKey = @SettingKey) " +
        "INSERT INTO filter.SettingDefinition (FeatureId, SettingKey, ValueType, DefaultValue, ActivationMode, OwnerComponent, Description) " +
        "VALUES (@FeatureId, @SettingKey, @ValueType, @DefaultValue, @ActivationMode, @OwnerComponent, @Description);";

    public static string SettingValueUpdateSql { get; } =
        "UPDATE filter.SettingValue SET SavedValue = @SavedValue, EffectiveValue = @EffectiveValue, " +
        "PendingActivation = @PendingActivation, LastApplyResult = @LastApplyResult, LastApplyAtUtc = @LastApplyAtUtc, " +
        "SavedAtUtc = SYSUTCDATETIME() " +
        "WHERE ScopeType = @ScopeType AND ScopeId = @ScopeId AND SettingId = " +
        "(SELECT SettingId FROM filter.SettingDefinition WHERE FeatureId = @FeatureId AND SettingKey = @SettingKey);";

    public static string SettingValueInsertSql { get; } =
        "INSERT INTO filter.SettingValue (SettingId, ScopeType, ScopeId, SavedValue, EffectiveValue, " +
        "PendingActivation, LastApplyResult, LastApplyAtUtc) " +
        "SELECT SettingId, @ScopeType, @ScopeId, @SavedValue, @EffectiveValue, @PendingActivation, @LastApplyResult, @LastApplyAtUtc " +
        "FROM filter.SettingDefinition " +
        "WHERE FeatureId = @FeatureId AND SettingKey = @SettingKey AND NOT EXISTS " +
        "(SELECT 1 FROM filter.SettingValue v WHERE v.SettingId = filter.SettingDefinition.SettingId " +
        "AND v.ScopeType = @ScopeType AND v.ScopeId = @ScopeId);";

    public static string ActionRequestInsertSql { get; } =
        "IF NOT EXISTS (SELECT 1 FROM filter.ActionRequest WHERE IdempotencyKey = @IdempotencyKey) " +
        "INSERT INTO filter.ActionRequest (RequestId, IdempotencyKey, ActionId, PrincipalId, Payload, Status, " +
        "ResultCode, RetryCount, CreatedAtUtc, ProcessedAtUtc, DeadLetterReason) " +
        "VALUES (@RequestId, @IdempotencyKey, @ActionId, @PrincipalId, @Payload, @Status, @ResultCode, " +
        "@RetryCount, @CreatedAtUtc, @ProcessedAtUtc, @DeadLetterReason);";

    public static string ActionRequestUpdateSql { get; } =
        "UPDATE filter.ActionRequest SET Status = @Status, RetryCount = @RetryCount, Payload = @Payload, " +
        "ProcessedAtUtc = @ProcessedAtUtc, DeadLetterReason = @DeadLetterReason " +
        "WHERE IdempotencyKey = @IdempotencyKey;";

    // AuditRecord base columns from 0001; Category/Outcome/tenant/FeatureId/IdempotencyKey
    // context columns from 0002 (additive). Saving audit events requires 0002 applied — a
    // missing column fails honestly via PersistenceOutcome.Fail (never silently skipped).
    public static string AuditEventInsertSql { get; } =
        "INSERT INTO filter.AuditRecord (ActorType, ActorId, Action, TargetType, TargetId, Detail, " +
        "CreatedAtUtc, Category, Outcome, ActorTenantId, TargetTenantId, FeatureId, IdempotencyKey) " +
        "VALUES (@ActorType, @ActorId, @Action, @TargetType, @TargetId, @Detail, @CreatedAtUtc, " +
        "@Category, @Outcome, @ActorTenantId, @TargetTenantId, @FeatureId, @IdempotencyKey);";

    // ---- pure parameter builders (unit-testable without a database) ----

    public static List<(string Name, object? Value)> BuildFeatureParameters(SettingDescriptor descriptor, string featureName, string domain)
    {
        return new List<(string, object?)>
        {
            ("@FeatureId", descriptor.FeatureId),
            ("@FeatureName", featureName),
            ("@Domain", domain),
            ("@Description", (string?)null),
        };
    }

    public static List<(string Name, object? Value)> BuildSettingParameters(SettingDescriptor descriptor, SettingSnapshot snapshot, string scopeType, string scopeId)
    {
        byte? pending = snapshot.PendingActivation == ActivationMode.IMMEDIATE ? null : (byte)snapshot.PendingActivation;
        return new List<(string, object?)>
        {
            ("@FeatureId", descriptor.FeatureId),
            ("@SettingKey", descriptor.SettingKey),
            ("@ValueType", descriptor.ValueType),
            ("@DefaultValue", descriptor.DefaultValue),
            ("@ActivationMode", (byte)descriptor.ActivationMode),
            ("@OwnerComponent", (byte)descriptor.Owner),
            ("@Description", descriptor.Description),
            ("@ScopeType", scopeType),
            ("@ScopeId", scopeId),
            ("@SavedValue", snapshot.SavedValue),
            ("@EffectiveValue", snapshot.EffectiveValue),
            ("@PendingActivation", pending),
            ("@LastApplyResult", snapshot.LastApplyResult),
            ("@LastApplyAtUtc", snapshot.LastApplyAtUtc?.UtcDateTime),
        };
    }

    public static List<(string Name, object? Value)> BuildActionParameters(ActionRequestSnapshot request)
    {
        return new List<(string, object?)>
        {
            ("@RequestId", request.RequestId),
            ("@IdempotencyKey", request.IdempotencyKey),
            ("@ActionId", request.ActionId),
            ("@PrincipalId", request.PrincipalId),
            ("@Payload", string.Join('\u001f', request.Args)),
            ("@Status", (byte)request.Status),
            ("@ResultCode", (int?)null),
            ("@RetryCount", request.RetryCount),
            ("@CreatedAtUtc", request.CreatedAtUtc.UtcDateTime),
            ("@ProcessedAtUtc", request.ProcessedAtUtc?.UtcDateTime),
            ("@DeadLetterReason", request.DeadLetterReason),
        };
    }

    // ---- IPersistence (compile-verified only until B-2 clears) ----

    public async Task<PersistenceOutcome> SaveSettingSnapshotAsync(SettingDescriptor descriptor, SettingSnapshot snapshot, string scopeType, string scopeId, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

            await ExecuteAsync(connection, transaction, FeatureInsertSql, BuildFeatureParameters(descriptor, descriptor.FeatureId, DomainOf(descriptor.FeatureId)), cancellationToken);
            await ExecuteAsync(connection, transaction, SettingDefinitionInsertSql, BuildSettingParameters(descriptor, snapshot, scopeType, scopeId), cancellationToken);
            await ExecuteAsync(connection, transaction, SettingValueUpdateSql, BuildSettingParameters(descriptor, snapshot, scopeType, scopeId), cancellationToken);
            await ExecuteAsync(connection, transaction, SettingValueInsertSql, BuildSettingParameters(descriptor, snapshot, scopeType, scopeId), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return PersistenceOutcome.Ok();
        }
        catch (Exception ex)
        {
            return PersistenceOutcome.Fail(ex.Message);
        }
    }

    public async Task<PersistenceOutcome> SaveActionRequestAsync(ActionRequestSnapshot request, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

            await ExecuteAsync(connection, transaction, ActionRequestInsertSql, BuildActionParameters(request), cancellationToken);
            await ExecuteAsync(connection, transaction, ActionRequestUpdateSql, BuildActionParameters(request), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return PersistenceOutcome.Ok();
        }
        catch (Exception ex)
        {
            return PersistenceOutcome.Fail(ex.Message);
        }
    }

    /// <summary>
    /// Persists one AuditEvent (Platform.Contracts) to filter.AuditRecord. ActorType is
    /// persisted as the 0001 varchar domain name; Category/Outcome as the 0002 tinyints.
    /// The ledger join key (IdempotencyKey) is preserved for ActionRequest correlation (§12).
    /// </summary>
    public async Task<PersistenceOutcome> SaveAuditEventAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

            await ExecuteAsync(connection, transaction, AuditEventInsertSql, BuildAuditEventParameters(auditEvent), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return PersistenceOutcome.Ok();
        }
        catch (Exception ex)
        {
            return PersistenceOutcome.Fail(ex.Message);
        }
    }

    public static List<(string Name, object? Value)> BuildAuditEventParameters(AuditEvent auditEvent)
    {
        string action = auditEvent.ActionId
            ?? (auditEvent.FeatureId is not null ? $"{auditEvent.Category}/{auditEvent.FeatureId}" : auditEvent.Category.ToString());
        string actorType = auditEvent.ActorType.ToString(); // 0001 varchar domain: Operator|Plugin|System|GameServer|Client

        return new List<(string Name, object? Value)>
        {
            ("@ActorType", actorType),
            ("@ActorId", auditEvent.ActorOperatorId),
            ("@Action", action),
            ("@TargetType", auditEvent.TargetTenantId is not null ? "Tenant" : null),
            ("@TargetId", auditEvent.TargetTenantId),
            ("@Detail", auditEvent.Detail),
            ("@CreatedAtUtc", auditEvent.EventUtc.UtcDateTime),
            ("@Category", (byte)auditEvent.Category),
            ("@Outcome", (byte)auditEvent.Outcome),
            ("@ActorTenantId", auditEvent.ActorTenantId),
            ("@TargetTenantId", auditEvent.TargetTenantId),
            ("@FeatureId", auditEvent.FeatureId),
            ("@IdempotencyKey", auditEvent.IdempotencyKey),
        };
    }

    // Registry-seeding insert (idempotent per FeatureId). Unlike FeatureInsertSql (setting-scope
    // default mode 11), this carries the catalog's feature-level activation mode and enabled flag
    // from the FeatureRegistryEntry contract (contracts-v1). Tier/Owner are not 0001 columns —
    // persisting them is an additive candidate for a future migration; not invented here.
    public static string FeatureDefinitionRegistryInsertSql { get; } =
        "IF NOT EXISTS (SELECT 1 FROM filter.FeatureDefinition WHERE FeatureId = @FeatureId) " +
        "INSERT INTO filter.FeatureDefinition (FeatureId, Name, Domain, Description, IsEnabled, ActivationMode) " +
        "VALUES (@FeatureId, @FeatureName, @Domain, @Description, @IsEnabled, @ActivationMode);";

    /// <summary>Maps one catalog entry into FeatureDefinition parameters (Domain derived from the ID prefix).</summary>
    public static List<(string Name, object? Value)> BuildRegistryEntryParameters(FeatureRegistryEntry entry)
    {
        int dash = entry.FeatureId.IndexOf('-');
        string domain = dash > 0 ? entry.FeatureId[..dash] : "DIAG";

        return new List<(string Name, object? Value)>
        {
            ("@FeatureId", entry.FeatureId),
            ("@FeatureName", entry.DisplayName),
            ("@Domain", domain),
            ("@Description", entry.Description),
            ("@IsEnabled", entry.EnabledByDefault ? 1 : 0),
            ("@ActivationMode", (byte)entry.ActivationMode),
        };
    }

    /// <summary>
    /// Seeds filter.FeatureDefinition from a validated registry snapshot (one idempotent insert
    /// per entry, single transaction). Callers should run RegistrySnapshot.Validate() first.
    /// </summary>
    public async Task<PersistenceOutcome> SaveRegistrySnapshotAsync(RegistrySnapshot snapshot, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

            foreach (FeatureRegistryEntry entry in snapshot.Entries)
            {
                await ExecuteAsync(connection, transaction, FeatureDefinitionRegistryInsertSql, BuildRegistryEntryParameters(entry), cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return PersistenceOutcome.Ok();
        }
        catch (Exception ex)
        {
            return PersistenceOutcome.Fail(ex.Message);
        }
    }

    private static string DomainOf(string featureId)
    {
        int dash = featureId.IndexOf('-');
        return dash > 0 ? featureId[..dash] : "DIAG";
    }

    private static async Task ExecuteAsync(SqlConnection connection, SqlTransaction transaction, string sql, List<(string Name, object? Value)> parameters, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        foreach ((string name, object? value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
