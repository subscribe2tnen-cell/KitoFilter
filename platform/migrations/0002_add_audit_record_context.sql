-- 0002_add_audit_record_context.sql
-- ADDITIVE ONLY: extends filter.AuditRecord (created by 0001) with the context columns the
-- AuditEvent contract (Platform.Contracts, contracts-v1: RegistryAndCommandContracts.cs) carries.
-- Product-owned Filter schema — original game databases (SRO_VT_ACCOUNT/SRO_VT_SHARD/SRO_VT_LOG)
-- are NEVER touched (AGENT.md §3.2).
-- Honest status: compile-reviewed only; NOT yet executed against a live SQL Server (blocker B-2).
-- Rollback: 0002_add_audit_record_context.rollback.sql (drops these columns/indexes only).

IF OBJECT_ID(N'filter.AuditRecord', N'U') IS NULL
    THROW 51000, 'filter.AuditRecord missing - apply migration 0001 first', 1;
GO

ALTER TABLE filter.AuditRecord ADD
    Category       tinyint       NOT NULL CONSTRAINT DF_AuditRecord_Category DEFAULT (6),  -- AuditCategory; System=6 backfills existing rows
    Outcome        tinyint       NOT NULL CONSTRAINT DF_AuditRecord_Outcome DEFAULT (2),   -- AuditOutcome; Executed=2 backfills existing rows
    ActorTenantId  nvarchar(64)  NULL,                                                     -- tenant scope of the actor (null = central)
    TargetTenantId nvarchar(64)  NULL,                                                     -- tenant isolation queries (AGENT.md §12)
    FeatureId      nvarchar(16)  NULL,                                                     -- catalog feature reference (SEC-001 style)
    IdempotencyKey nvarchar(128) NULL;                                                     -- joins to filter.ActionRequest ledger
GO

CREATE NONCLUSTERED INDEX IX_AuditRecord_Category_CreatedAt
    ON filter.AuditRecord (Category, CreatedAtUtc DESC);
GO

CREATE NONCLUSTERED INDEX IX_AuditRecord_Idempotency
    ON filter.AuditRecord (IdempotencyKey);
GO
