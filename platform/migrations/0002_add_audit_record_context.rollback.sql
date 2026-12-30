-- 0002_add_audit_record_context.rollback.sql
-- Reverse of 0002: drops the indexes and columns 0002 added. Additive-migration rollback —
-- loses only audit context columns written after 0002 (AuditRecord base columns survive).
-- Never touches original game databases (AGENT.md §3.2).

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditRecord_Idempotency'
           AND object_id = OBJECT_ID(N'filter.AuditRecord', N'U'))
    DROP INDEX IX_AuditRecord_Idempotency ON filter.AuditRecord;
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditRecord_Category_CreatedAt'
           AND object_id = OBJECT_ID(N'filter.AuditRecord', N'U'))
    DROP INDEX IX_AuditRecord_Category_CreatedAt ON filter.AuditRecord;
GO

IF COL_LENGTH(N'filter.AuditRecord', N'IdempotencyKey') IS NOT NULL
    ALTER TABLE filter.AuditRecord DROP COLUMN IdempotencyKey;
GO
IF COL_LENGTH(N'filter.AuditRecord', N'FeatureId') IS NOT NULL
    ALTER TABLE filter.AuditRecord DROP COLUMN FeatureId;
GO
IF COL_LENGTH(N'filter.AuditRecord', N'TargetTenantId') IS NOT NULL
    ALTER TABLE filter.AuditRecord DROP COLUMN TargetTenantId;
GO
IF COL_LENGTH(N'filter.AuditRecord', N'ActorTenantId') IS NOT NULL
    ALTER TABLE filter.AuditRecord DROP COLUMN ActorTenantId;
GO
IF COL_LENGTH(N'filter.AuditRecord', N'Outcome') IS NOT NULL
    ALTER TABLE filter.AuditRecord DROP COLUMN Outcome;
GO
IF COL_LENGTH(N'filter.AuditRecord', N'Category') IS NOT NULL
    ALTER TABLE filter.AuditRecord DROP COLUMN Category;
GO
