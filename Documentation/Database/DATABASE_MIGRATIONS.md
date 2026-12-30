# DATABASE_MIGRATIONS.md

> Required by `AGENT.md` §15 (deliverables). Registry and policy for **product-owned Filter DB** migrations.
> Created: 2026-12-27. Owner: `platform/` integration tree (separate from the four foundation repos, AGENT.md §3.1).

---

## 1. Framework

- Location: `platform/src/Platform.Database/` (`MigrationRunner`, `SqlServerMigrationExecutor`, `MigrationCatalog`, `SqlBatch`).
- Contract: `platform/README.md`, code doc comments. Contract version: `contracts-v1`.
- Semantics:
  - **Forward-only** additions preferred; edits to applied migrations are **forbidden** (checksum journal, fail-closed).
  - Journal: `platform.__SchemaMigration` (MigrationId PK, Name, SHA-256 checksum, AppliedAtUtc, AppliedBy, DurationMs).
  - Ordering by 4-digit `NNNN` prefix; GO-batch splitting handled by the runner (SqlClient does not parse `GO`).
  - Each migration ships an optional `.rollback.sql`; rollback runs in reverse order and removes journal rows. Rollbacks are best-effort and **must be staging-tested before production** (AGENT.md §14).
  - Dry-run (`PlanAsync`) reports pending/applied state without changes.
- Test evidence (2026-12-27): **25/25 xUnit tests pass** (`dotnet test platform.slnx -c Release`) covering batch splitting, checksum stability, ordering, idempotent re-apply, checksum-mismatch fail-closed, failure isolation (earlier migrations stay applied), reverse rollback, missing-rollback error, plan reporting, contract validation (12 activation modes, feature-ID format).
- **Honest limitation:** the SQL Server executor is compile-verified only — no MSSQL instance exists in this environment (blocker B-2, `REPOSITORY_AUDIT.md` §7). 0001 has **not been executed** against a live SQL Server. Execution against a staging instance is the first acceptance step once a DB is provided.

## 2. Migration registry

| Version | Name | Purpose | Forward script | Rollback script | Status |
|---|---|---|---|---|---|
| 0001 | `initial_filter_db` | Product Filter DB v1: `filter.FeatureDefinition`, `filter.FeatureRuntimeState`, `filter.SettingDefinition`, `filter.SettingValue` (with activation modes), `filter.AuditRecord` (+indexes), `filter.ActionRequest` (idempotency key, retry/dead-letter), `filter.PluginMetadata`, `filter.Customer`, `filter.LicenseRef`, journal `platform.__SchemaMigration` | `platform/migrations/0001_initial_filter_db.sql` | `platform/migrations/0001_initial_filter_db.rollback.sql` | `DESIGNED` — reviewed, unit-tested runner, **not yet DB-executed** |
| 0002 | `add_audit_record_context` | **ADDITIVE only**: extends `filter.AuditRecord` with `AuditEvent` contract context columns — `Category`/`Outcome` (tinyint, defaults backfill 6/2), `ActorTenantId`, `TargetTenantId`, `FeatureId`, `IdempotencyKey` (ledger join) + indexes `IX_AuditRecord_Category_CreatedAt`, `IX_AuditRecord_Idempotency`. Never touches `SRO_VT_*` | `platform/migrations/0002_add_audit_record_context.sql` | `platform/migrations/0002_add_audit_record_context.rollback.sql` | `DESIGNED` — compile-reviewed, schema-drift guarded by tests (PersistenceContractTests), **not yet DB-executed** |

Schema notes (all additive, product-owned only — never touches `SRO_VT_*` game data):
- `SettingValue` distinguishes `SavedValue` / `EffectiveValue` / `PendingActivation` / `LastApplyResult` per AGENT.md §10 (saved ≠ effective).
- `ActionRequest` enforces `UNIQUE(IdempotencyKey)` (duplicate-delivery prevention), bounded `Status` lifecycle (Pending→Authorized→Executing→Succeeded/Failed/Rejected/DeadLettered), and carries validated args only — never client SQL.
- `LicenseRef` stores `SHA-256` key hashes only (no plaintext secrets, AGENT.md §12).
- Feature domain prefixes constrained by CHECK to the AGENT.md §15.13 set.

## 3. How to add a migration (rules)

1. New file `platform/migrations/NNNN_name.sql` (+ optional `NNNN_name.rollback.sql`); `NNNN` strictly increasing, never reused or edited.
2. Additive DDL only; wrap creates in `IF OBJECT_ID(...) IS NULL` / `IF NOT EXISTS` guards (idempotent under the journal anyway).
3. `--` header comment states purpose + which AGENT.md section motivates it.
4. Any change to original game DBs (`SRO_VT_*`) requires explicit justification, narrow scope, and a verified rollback — default answer is **no** (AGENT.md §3.2).
5. Update this registry; run `dotnet test`; record results.

## 4. Rollback policy

- Product Filter DB: reverse-apply documented rollback scripts via `MigrationRunner.RollbackToAsync`.
- Original game DBs: product migrations never alter them; rollback of original-DB objects is out of scope by design.
- Runtime rollout: rollback of a *feature* additionally requires flipping `FeatureRuntimeState`/`SettingValue` effective state and honoring the setting's `ActivationMode` (see future `RUNTIME_CONFIGURATION_ACTIVATION.md`).
