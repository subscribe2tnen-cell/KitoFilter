// SQL Server implementation of IMigrationExecutor (Microsoft.Data.SqlClient).
// Transaction semantics: the MigrationRunner coordinates batches + journal writes; this
// executor runs each statement on its own short-lived connection in autocommit mode, and
// the journal table (platform.__SchemaMigration, created by migration 0001 or ensured
// idempotently here) is the source of truth. Checksum mismatch on re-apply fails closed
// in the runner (editing an applied migration is forbidden — AGENT.md §14).
//
// Product-owned Filter schema only — never touches SRO_VT_ACCOUNT/SRO_VT_SHARD/SRO_VT_LOG.

using Microsoft.Data.SqlClient;

namespace Platform.Database;

public sealed class SqlMigrationExecutor : IMigrationExecutor
{
    private readonly string _connectionString;

    public SqlMigrationExecutor(string connectionString)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
    }

    public async Task EnsureJournalTableAsync(CancellationToken ct = default)
    {
        const string sql =
            """
            IF SCHEMA_ID(N'platform') IS NULL EXEC(N'CREATE SCHEMA platform;');
            IF OBJECT_ID(N'platform.__SchemaMigration', N'U') IS NULL
            CREATE TABLE platform.__SchemaMigration (
                MigrationId  int           NOT NULL CONSTRAINT PK___SchemaMigration PRIMARY KEY,
                Name         nvarchar(128) NOT NULL,
                ChecksumSha  char(64)      NOT NULL,
                AppliedAtUtc datetime2     NOT NULL CONSTRAINT DF_SchemaMigration_AppliedAtUtc DEFAULT SYSUTCDATETIME(),
                AppliedBy    nvarchar(128) NULL,
                DurationMs   bigint        NOT NULL CONSTRAINT DF_SchemaMigration_DurationMs DEFAULT (0)
            );
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyDictionary<int, string>> GetAppliedAsync(CancellationToken ct = default)
    {
        var applied = new Dictionary<int, string>();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(
            "SELECT MigrationId, ChecksumSha FROM platform.__SchemaMigration;", connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            applied.Add(reader.GetInt32(0), reader.GetString(1));
        }

        return applied;
    }

    public async Task ExecuteBatchAsync(string batch, CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(batch, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task RecordAppliedAsync(MigrationScript migration, long durationMs, CancellationToken ct = default)
    {
        const string sql =
            "INSERT INTO platform.__SchemaMigration (MigrationId, Name, ChecksumSha, AppliedBy, DurationMs) " +
            "VALUES (@MigrationId, @Name, @ChecksumSha, SUSER_SNAME(), @DurationMs);";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@MigrationId", migration.MigrationId);
        command.Parameters.AddWithValue("@Name", migration.Name);
        command.Parameters.AddWithValue("@ChecksumSha", migration.ChecksumSha256);
        command.Parameters.AddWithValue("@DurationMs", durationMs);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task RecordRemovedAsync(int migrationId, CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(
            "DELETE FROM platform.__SchemaMigration WHERE MigrationId = @MigrationId;", connection);
        command.Parameters.AddWithValue("@MigrationId", migrationId);
        await command.ExecuteNonQueryAsync(ct);
    }
}
