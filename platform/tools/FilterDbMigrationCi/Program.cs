// CI harness for the Filter DB migrations (AGENT.md §14; GitHub Actions job mssql-migration-check).
// Runs the real MigrationRunner + SqlMigrationExecutor against an isolated CI database.
// NEVER pointed at live game databases — the job also proves sys.databases contains no SRO_VT_*.
//
// Usage (connection string via env FILTERDB_CI_CONNECTION — never argv, keeps secrets out of logs):
//   dotnet run --project tools/FilterDbMigrationCi -- plan
//   dotnet run --project tools/FilterDbMigrationCi -- apply            (prints applied=N, exit 0)
//   dotnet run --project tools/FilterDbMigrationCi -- reapply          (exit 1 unless applied=0 → idempotency proof)
//   dotnet run --project tools/FilterDbMigrationCi -- rollback <targetId>
//   dotnet run --project tools/FilterDbMigrationCi -- expect-applied <id> [<id> ...]

using Platform.Database;

string? connectionString = Environment.GetEnvironmentVariable("FILTERDB_CI_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("FILTERDB_CI_CONNECTION env var not set — refusing to run.");
    return 2;
}

// migrations dir: default <repo>/platform/migrations, or override via FILTERDB_CI_MIGRATIONS
string migrationsDir = Environment.GetEnvironmentVariable("FILTERDB_CI_MIGRATIONS")
    ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "migrations"));
if (!Directory.Exists(migrationsDir))
{
    Console.Error.WriteLine($"Migrations directory not found: {migrationsDir}");
    return 2;
}

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: <plan|apply|reapply|rollback <targetId>|expect-applied <id...>>");
    return 2;
}

string command = args[0].ToLowerInvariant();
IReadOnlyList<MigrationScript> migrations = MigrationCatalog.LoadFromDirectory(migrationsDir);
var runner = new MigrationRunner(new SqlMigrationExecutor(connectionString));

Console.WriteLine($"migrations discovered: {migrations.Count} ({string.Join(", ", migrations.Select(m => $"{m.MigrationId:D4}_{m.Name}"))})");

try
{
    switch (command)
    {
        case "plan":
        {
            foreach (MigrationPlanItem item in await runner.PlanAsync(migrations))
            {
                Console.WriteLine($"  {item.MigrationId:D4} {item.Name} checksum={item.ChecksumSha256[..12]}… applied={item.AlreadyApplied}");
            }
            return 0;
        }

        case "apply":
        {
            int applied = await runner.ApplyAsync(migrations);
            Console.WriteLine($"applied={applied}");
            return 0;
        }

        case "reapply":
        {
            int applied = await runner.ApplyAsync(migrations);
            Console.WriteLine($"applied={applied}");
            if (applied != 0)
            {
                Console.Error.WriteLine("IDEMPOTENCY VIOLATION: re-applying an up-to-date catalog executed migrations.");
                return 1;
            }
            Console.WriteLine("idempotency OK (second apply executed 0 migrations)");
            return 0;
        }

        case "rollback" when args.Length >= 2 && int.TryParse(args[1], out int targetId):
        {
            int rolledBack = await runner.RollbackToAsync(migrations, targetId);
            Console.WriteLine($"rolledBack={rolledBack} (down to and including {targetId:D4})");
            return 0;
        }

        case "expect-applied" when args.Length >= 2:
        {
            var expected = args.Skip(1).Select(int.Parse).ToHashSet();
            IReadOnlyList<MigrationPlanItem> plan = await runner.PlanAsync(migrations);
            var mismatches = plan.Where(p => p.AlreadyApplied != expected.Contains(p.MigrationId)).ToList();
            foreach (MigrationPlanItem item in mismatches)
            {
                Console.Error.WriteLine($"MISMATCH: {item.MigrationId:D4} applied={item.AlreadyApplied} expected={expected.Contains(item.MigrationId)}");
            }
            return mismatches.Count == 0 ? 0 : 1;
        }

        default:
            Console.Error.WriteLine($"Unknown command '{command}'.");
            return 2;
    }
}
catch (Exception ex)
{
    // fail closed, honestly: a real error (unreachable server, checksum mismatch,
    // migration failure) is reported as a clean message + non-zero exit — no fake success.
    Console.Error.WriteLine($"FAILED: {ex.Message}");
    return 1;
}
