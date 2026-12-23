-- ============================================================================
-- Migration 012: Phase 5 — Scoring Governance, Calibration Workflow & Period Close
-- Idempotent, GO-free SQL Server migration.
-- ============================================================================

-- 1. CalibrationSession audit columns for governed OPEN -> UNDER_REVIEW -> LOCKED workflow
IF COL_LENGTH(N'dbo.CalibrationSession', N'ReviewedBy') IS NULL
    ALTER TABLE [dbo].[CalibrationSession] ADD [ReviewedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.CalibrationSession', N'ReviewedAtUtc') IS NULL
    ALTER TABLE [dbo].[CalibrationSession] ADD [ReviewedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.CalibrationSession', N'LockedBy') IS NULL
    ALTER TABLE [dbo].[CalibrationSession] ADD [LockedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.CalibrationSession', N'LockReason') IS NULL
    ALTER TABLE [dbo].[CalibrationSession] ADD [LockReason] NVARCHAR(500) NULL;

-- 2. Data integrity CHECK constraints (non-duplicative with migration 004)
IF OBJECT_ID(N'dbo.CK_ScorecardSnapshot_CompletenessRange', N'C') IS NULL
    ALTER TABLE [dbo].[ScorecardSnapshot]
        ADD CONSTRAINT [CK_ScorecardSnapshot_CompletenessRange]
        CHECK ([CompletenessPct] >= 0 AND [CompletenessPct] <= 100);

IF OBJECT_ID(N'dbo.CK_ScorecardSnapshot_RatingRange', N'C') IS NULL
    ALTER TABLE [dbo].[ScorecardSnapshot]
        ADD CONSTRAINT [CK_ScorecardSnapshot_RatingRange]
        CHECK ([FinalRating] >= 1 AND [FinalRating] <= 5);

IF OBJECT_ID(N'dbo.CK_CalibrationSession_Status', N'C') IS NULL
    ALTER TABLE [dbo].[CalibrationSession]
        ADD CONSTRAINT [CK_CalibrationSession_Status]
        CHECK ([Status] IN (N'OPEN', N'UNDER_REVIEW', N'LOCKED'));

IF OBJECT_ID(N'dbo.CK_CalibrationAdjustment_DeltaBound', N'C') IS NULL
    ALTER TABLE [dbo].[CalibrationAdjustment]
        ADD CONSTRAINT [CK_CalibrationAdjustment_DeltaBound]
        CHECK (ABS([AdjustmentDeltaPct]) <= 30);

IF OBJECT_ID(N'dbo.CK_CalibrationAdjustment_SubjectType', N'C') IS NULL
    ALTER TABLE [dbo].[CalibrationAdjustment]
        ADD CONSTRAINT [CK_CalibrationAdjustment_SubjectType]
        CHECK ([SubjectType] IN (N'UNIT', N'EMPLOYEE'));

IF OBJECT_ID(N'dbo.CK_CalibrationAdjustment_PostScoreNonNeg', N'C') IS NULL
    ALTER TABLE [dbo].[CalibrationAdjustment]
        ADD CONSTRAINT [CK_CalibrationAdjustment_PostScoreNonNeg]
        CHECK ([PostCalibrationScore] >= 0);

-- 3. Scale & lineage lookup indexes
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardSnapshot_Parent' AND object_id = OBJECT_ID(N'dbo.ScorecardSnapshot'))
    CREATE INDEX [IX_ScorecardSnapshot_Parent]
        ON [dbo].[ScorecardSnapshot] ([ParentSnapshotId])
        WHERE [ParentSnapshotId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CalibrationSession_Cycle_Period_Status' AND object_id = OBJECT_ID(N'dbo.CalibrationSession'))
    CREATE INDEX [IX_CalibrationSession_Cycle_Period_Status]
        ON [dbo].[CalibrationSession] ([CycleId], [PeriodId], [Status]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CalibrationAdjustment_Session_Subject' AND object_id = OBJECT_ID(N'dbo.CalibrationAdjustment'))
    CREATE INDEX [IX_CalibrationAdjustment_Session_Subject]
        ON [dbo].[CalibrationAdjustment] ([SessionId], [SubjectType], [SubjectId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UnitPerformanceSummary_Cycle_Period' AND object_id = OBJECT_ID(N'dbo.UnitPerformanceSummary'))
    CREATE INDEX [IX_UnitPerformanceSummary_Cycle_Period]
        ON [dbo].[UnitPerformanceSummary] ([CycleId], [PeriodId], [UnitId]);
