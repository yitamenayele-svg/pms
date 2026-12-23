-- =============================================================================
-- Migration 011: Phase 4 — Performance Execution, Actuals Entry,
-- Evidence Custody & Multi-Level Verification Governance
-- Idempotent, GO-free SQL Server migration (matches EpmsDbContext entity names).
-- =============================================================================

-- 1. EvidenceDocument review & rejection audit columns
IF COL_LENGTH(N'dbo.EvidenceDocument', N'ReviewedBy') IS NULL
    ALTER TABLE [dbo].[EvidenceDocument] ADD [ReviewedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.EvidenceDocument', N'ReviewedAtUtc') IS NULL
    ALTER TABLE [dbo].[EvidenceDocument] ADD [ReviewedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.EvidenceDocument', N'RejectionReason') IS NULL
    ALTER TABLE [dbo].[EvidenceDocument] ADD [RejectionReason] NVARCHAR(500) NULL;

-- 2. Integrity CHECK constraints on PerformanceActual
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PerformanceActual_SubjectType')
    ALTER TABLE [dbo].[PerformanceActual] WITH CHECK
        ADD CONSTRAINT [CK_PerformanceActual_SubjectType]
        CHECK ([SubjectType] IN (N'UNIT', N'EMPLOYEE'));

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PerformanceActual_VolumeWeightNonNegative')
    ALTER TABLE [dbo].[PerformanceActual] WITH CHECK
        ADD CONSTRAINT [CK_PerformanceActual_VolumeWeightNonNegative]
        CHECK ([VolumeWeight] IS NULL OR [VolumeWeight] >= 0);

-- 3. Scale indexes for verification queues, restatement lineage, and custody logs
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceActual_Subject_Status' AND object_id = OBJECT_ID(N'dbo.PerformanceActual'))
    CREATE INDEX [IX_PerformanceActual_Subject_Status]
        ON [dbo].[PerformanceActual] ([SubjectType], [SubjectId], [Status])
        INCLUDE ([KpiId], [PeriodId], [AchievementPct], [RAGStatus], [IsLocked]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceActual_Supersedes' AND object_id = OBJECT_ID(N'dbo.PerformanceActual'))
    CREATE INDEX [IX_PerformanceActual_Supersedes]
        ON [dbo].[PerformanceActual] ([SupersedesActualId])
        WHERE [SupersedesActualId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EvidenceDocument_Actual_Tamper' AND object_id = OBJECT_ID(N'dbo.EvidenceDocument'))
    CREATE INDEX [IX_EvidenceDocument_Actual_Tamper]
        ON [dbo].[EvidenceDocument] ([ActualId], [TamperStatus])
        WHERE [ActualId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EvidenceDocument_Task_Tamper' AND object_id = OBJECT_ID(N'dbo.EvidenceDocument'))
    CREATE INDEX [IX_EvidenceDocument_Task_Tamper]
        ON [dbo].[EvidenceDocument] ([TaskId], [TamperStatus])
        WHERE [TaskId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ActualVerificationHistory_Actual_Created' AND object_id = OBJECT_ID(N'dbo.ActualVerificationHistory'))
    CREATE INDEX [IX_ActualVerificationHistory_Actual_Created]
        ON [dbo].[ActualVerificationHistory] ([ActualId], [CreatedAtUtc] DESC);
