using Platform.Contracts;
using Platform.Database;
using Xunit;

namespace Platform.Tests;

/// <summary>
/// Schema/persistence contract tests: the FilterDbSchema contract stays in sync with the
/// migration files, migration 0002 is additive with a real rollback, and the new
/// command/activation/audit payloads map completely into parameterized SQL (no caller
/// text ever reaches SQL text — AGENT.md §12). Pure tests — B-2 (no live MSSQL) honestly
/// NOT covered here; execution evidence remains a staging task.
/// </summary>
public class MigrationContractTests
{
    private static string FindMigrationsDirectory()
    {
        // walk up from the test output to the repo root that owns the migrations/ folder
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "migrations", "0001_initial_filter_db.sql")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "migrations");
    }

    [Fact]
    public void RealMigrations_Discovered_WithRollbacks()
    {
        IReadOnlyList<MigrationScript> migrations = MigrationCatalog.LoadFromDirectory(FindMigrationsDirectory());

        MigrationScript m1 = Assert.Single(migrations, m => m.MigrationId == 1);
        Assert.Equal("initial_filter_db", m1.Name);
        Assert.NotNull(m1.RollbackSql);

        MigrationScript m2 = Assert.Single(migrations, m => m.MigrationId == 2);
        Assert.Equal("add_audit_record_context", m2.Name);
        Assert.NotNull(m2.RollbackSql);
        Assert.NotEqual(m1.ChecksumSha256, m2.ChecksumSha256);
    }

    [Fact]
    public void Migration0002_IsAdditive_AndNeverTouchesGameSchemas()
    {
        IReadOnlyList<MigrationScript> migrations = MigrationCatalog.LoadFromDirectory(FindMigrationsDirectory());
        MigrationScript m2 = Assert.Single(migrations, m => m.MigrationId == 2);

        // statement text only — comment lines are documentation and may mention game DBs
        // (as the never-touch list) without touching them
        static string Statements(string sql) => string.Join('\n',
            sql.Split('\n').Where(line => !line.TrimStart().StartsWith("--")));

        string forward = Statements(m2.ForwardSql!);
        Assert.Contains("ALTER TABLE filter.AuditRecord ADD", forward);
        Assert.DoesNotContain("DROP TABLE", forward);
        Assert.DoesNotContain("SRO_VT", forward, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE FROM", forward);

        string rollback = Statements(m2.RollbackSql!);
        Assert.DoesNotContain("DROP TABLE", rollback);                    // column/index drops only
        Assert.DoesNotContain("SRO_VT", rollback, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DROP COLUMN IdempotencyKey", rollback);
        Assert.Contains("DROP COLUMN Category", rollback);
    }

    [Fact]
    public void AuditColumns_SchemaContract_MatchesMigrationFiles()
    {
        IReadOnlyList<MigrationScript> migrations = MigrationCatalog.LoadFromDirectory(FindMigrationsDirectory());
        string allSql = string.Join('\n', migrations.Select(m => m.ForwardSql + "\n" + m.RollbackSql));

        foreach (string column in FilterDbSchema.AuditRecordColumns)
        {
            Assert.True(allSql.Contains(column, StringComparison.Ordinal),
                $"schema contract column '{column}' missing from migration files (schema drift)");
        }
    }
}

public class AuditPersistenceMappingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static AuditEvent CommandAuditEvent()
    {
        var request = new PanelCommandRequest
        {
            CommandId = Guid.NewGuid(),
            IdempotencyKey = IdempotencyKey.NewKey("notice", Now),
            IssuedUtc = Now,
            OperatorId = "op-1",
            OperatorTenantId = "cust-1",
            TargetTenantId = "cust-1",
            FeatureId = "AUTO-011",
            ActionId = "NOTICE-SEND",
            Args = new[] { "hello" },
        };
        var result = new PanelCommandResult
        {
            CommandId = request.CommandId, Status = PanelCommandStatus.Accepted, Message = "accepted for execution",
        };
        return AuditEvent.FromCommandResult(request, result, Now);
    }

    [Fact]
    public void AuditEvent_Parameters_MappingComplete()
    {
        AuditEvent audit = CommandAuditEvent();
        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildAuditEventParameters(audit);

        Assert.Equal(13, parameters.Count);

        Assert.Contains(parameters, p => p.Name == "@ActorType" && Equals(p.Value, "Operator"));   // 0001 varchar domain
        Assert.Contains(parameters, p => p.Name == "@ActorId" && Equals(p.Value, "op-1"));
        Assert.Contains(parameters, p => p.Name == "@Action" && Equals(p.Value, "NOTICE-SEND"));   // ActionId wins when present
        Assert.Contains(parameters, p => p.Name == "@TargetType" && Equals(p.Value, "Tenant"));
        Assert.Contains(parameters, p => p.Name == "@TargetId" && Equals(p.Value, "cust-1"));
        Assert.Contains(parameters, p => p.Name == "@Category" && Equals(p.Value, (byte)AuditCategory.PanelCommand));
        Assert.Contains(parameters, p => p.Name == "@Outcome" && Equals(p.Value, (byte)AuditOutcome.Allowed));
        Assert.Contains(parameters, p => p.Name == "@ActorTenantId" && Equals(p.Value, "cust-1"));
        Assert.Contains(parameters, p => p.Name == "@IdempotencyKey" && Equals(p.Value, audit.IdempotencyKey));
        Assert.Contains(parameters, p => p.Name == "@FeatureId" && Equals(p.Value, "AUTO-011"));
    }

    [Fact]
    public void AuditEvent_Action_ComposesFromCategory_WhenNoActionId()
    {
        var principal = new OperatorPrincipal("op-1", "cust-1", PanelPermission.FeatureConfigWrite, Now.AddMinutes(5));
        AuditEvent audit = AuditEvent.FromDecision(
            AuthorizationDecision.Allow("allowed"), AuditCategory.SettingChange, principal, "cust-1", Now, "AUTO-011");

        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildAuditEventParameters(audit);
        Assert.Contains(parameters, p => p.Name == "@Action" && Equals(p.Value, "SettingChange/AUTO-011"));
        // FromDecision carries the tenant target → TargetType/TargetId populated
        Assert.Contains(parameters, p => p.Name == "@TargetType" && Equals(p.Value, "Tenant"));
        Assert.Contains(parameters, p => p.Name == "@TargetId" && Equals(p.Value, "cust-1"));
        Assert.Null(parameters.Single(p => p.Name == "@IdempotencyKey").Value);
    }

    [Fact]
    public void AuditEventInsertSql_ReferencesOnlySchemaColumns()
    {
        // every column in the INSERT list must exist in the schema contract (drift guard);
        // AuditId (IDENTITY) is correctly absent — it is never inserted.
        string insertSql = FilterDbPersistence.AuditEventInsertSql;
        string columnList = insertSql[insertSql.IndexOf('(')..insertSql.IndexOf("VALUES")];

        Assert.DoesNotContain("AuditId", columnList);
        foreach (string column in FilterDbSchema.AuditRecordColumns.Where(c => c != "AuditId"))
        {
            Assert.Contains(column, columnList);
        }
    }

    [Fact]
    public void InsertSql_NeverEmbedsCallerText()
    {
        const string injection = "'; DROP TABLE filter.AuditRecord; --";
        var audit = CommandAuditEvent() with
        {
            Detail = injection,
            ActorOperatorId = injection,
            TargetTenantId = injection,
        };

        string sql = FilterDbPersistence.AuditEventInsertSql;
        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildAuditEventParameters(audit);

        Assert.DoesNotContain(injection, sql); // values stay in parameters, never in SQL text
        Assert.Contains(parameters, p => p.Name == "@Detail" && Equals(p.Value, injection));
        Assert.Contains(parameters, p => p.Name == "@ActorId" && Equals(p.Value, injection));
    }
}

public class ActivationPersistenceMappingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static SettingActivationRecord Record(ActivationMode? pending, string saved = "120", string? effective = "300")
        => new()
        {
            FeatureId = "AUTO-011",
            SettingKey = "NoticeIntervalSeconds",
            ScopeType = "Global",
            ScopeId = string.Empty,
            SavedValue = saved,
            EffectiveValue = effective,
            PendingActivation = pending,
            LastApplyResult = null,
        };

    [Fact]
    public void ActivationRecord_ToSnapshot_PreservesPendingSemantics()
    {
        SettingSnapshot pending = Record(ActivationMode.NEXT_LOGIN).ToSnapshot();
        Assert.Equal(ActivationMode.NEXT_LOGIN, pending.PendingActivation);
        Assert.False(pending.IsEffective);

        SettingSnapshot applied = Record(null, saved: "120", effective: "120").ToSnapshot();
        // null pending maps to IMMEDIATE semantics: never-pending = effective-at-set-time or already applied
        Assert.Equal(ActivationMode.IMMEDIATE, applied.PendingActivation);
        Assert.True(applied.IsEffective);
    }

    [Fact]
    public async Task PendingApply_RoundTripsIntoParameters_ThenApplies()
    {
        SettingActivationRecord record = Record(ActivationMode.FILTER_RESTART);
        SettingDescriptor descriptor = new()
        {
            FeatureId = record.FeatureId,
            SettingKey = record.SettingKey,
            ValueType = "int",
            DefaultValue = "300",
            ActivationMode = ActivationMode.FILTER_RESTART,
            Owner = ComponentOwner.DuckSoupPlugin,
        };

        var before = FilterDbPersistence.BuildSettingParameters(
            descriptor, record.ToSnapshot(), record.ScopeType, record.ScopeId);
        Assert.Contains(before, p => p.Name == "@PendingActivation" && Equals(p.Value, (byte)ActivationMode.FILTER_RESTART));
        Assert.Contains(before, p => p.Name == "@ScopeType" && Equals(p.Value, "Global"));

        (SettingActivationRecord? applied, AuthorizationDecision decision) = ActivationStatePolicy.Apply(record, Now);
        Assert.True(decision.Allowed, decision.Reason);

        var after = FilterDbPersistence.BuildSettingParameters(
            descriptor, applied!.ToSnapshot(), record.ScopeType, record.ScopeId);
        Assert.Contains(after, p => p.Name == "@PendingActivation" && p.Value is null);       // pending cleared...
        Assert.Contains(after, p => p.Name == "@LastApplyResult" && Equals(p.Value, "applied")); // ...and honestly stamped
    }
}
