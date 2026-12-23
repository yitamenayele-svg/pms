-- =============================================================================
-- Migration 009: Phase 2 — Strategic Planning Governance, Approval Audit Fields,
-- Weight-Balance Constraints, Uniqueness & Scale Indexes
-- Idempotent, GO-free SQL Server migration (matches EpmsDbContext entity names).
-- =============================================================================

-- 1. PlanningCycle governance & workflow tracking columns
IF COL_LENGTH(N'dbo.PlanningCycle', N'SubmittedBy') IS NULL
    ALTER TABLE [dbo].[PlanningCycle] ADD [SubmittedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.PlanningCycle', N'SubmittedAtUtc') IS NULL
    ALTER TABLE [dbo].[PlanningCycle] ADD [SubmittedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.PlanningCycle', N'ReturnedReason') IS NULL
    ALTER TABLE [dbo].[PlanningCycle] ADD [ReturnedReason] NVARCHAR(500) NULL;

IF COL_LENGTH(N'dbo.PlanningCycle', N'ClosedBy') IS NULL
    ALTER TABLE [dbo].[PlanningCycle] ADD [ClosedBy] NVARCHAR(256) NULL;

-- 2. StrategicObjective governance & workflow tracking columns
IF COL_LENGTH(N'dbo.StrategicObjective', N'SubmittedBy') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD [SubmittedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.StrategicObjective', N'SubmittedAtUtc') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD [SubmittedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.StrategicObjective', N'ReturnedReason') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD [ReturnedReason] NVARCHAR(500) NULL;

-- 3. KPI governance & workflow tracking columns
IF COL_LENGTH(N'dbo.KPI', N'SubmittedBy') IS NULL
    ALTER TABLE [dbo].[KPI] ADD [SubmittedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.KPI', N'SubmittedAtUtc') IS NULL
    ALTER TABLE [dbo].[KPI] ADD [SubmittedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.KPI', N'ApprovedBy') IS NULL
    ALTER TABLE [dbo].[KPI] ADD [ApprovedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.KPI', N'ApprovedAtUtc') IS NULL
    ALTER TABLE [dbo].[KPI] ADD [ApprovedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.KPI', N'ReturnedReason') IS NULL
    ALTER TABLE [dbo].[KPI] ADD [ReturnedReason] NVARCHAR(500) NULL;

-- 4. Integrity CHECK constraints (guarded with IF NOT EXISTS so re-runs stay idempotent)
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PlanningCycle_DateOrder')
    ALTER TABLE [dbo].[PlanningCycle] WITH CHECK
        ADD CONSTRAINT [CK_PlanningCycle_DateOrder] CHECK ([EndDateUtc] > [StartDateUtc]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PlanningCycle_CapPolicy')
    ALTER TABLE [dbo].[PlanningCycle] WITH CHECK
        ADD CONSTRAINT [CK_PlanningCycle_CapPolicy] CHECK ([CapPolicyDefaultPct] >= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PlanningCycle_PipThreshold')
    ALTER TABLE [dbo].[PlanningCycle] WITH CHECK
        ADD CONSTRAINT [CK_PlanningCycle_PipThreshold] CHECK ([PipTriggerThresholdPct] >= 0 AND [PipTriggerThresholdPct] <= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PlanningCycle_NoSelfParent')
    ALTER TABLE [dbo].[PlanningCycle] WITH CHECK
        ADD CONSTRAINT [CK_PlanningCycle_NoSelfParent] CHECK ([ParentCycleId] IS NULL OR [ParentCycleId] <> [CycleId]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Perspective_WeightRange')
    ALTER TABLE [dbo].[Perspective] WITH CHECK
        ADD CONSTRAINT [CK_Perspective_WeightRange] CHECK ([WeightPct] >= 0 AND [WeightPct] <= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StrategicObjective_WeightRange')
    ALTER TABLE [dbo].[StrategicObjective] WITH CHECK
        ADD CONSTRAINT [CK_StrategicObjective_WeightRange] CHECK ([WeightPct] >= 0 AND [WeightPct] <= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_KPI_WeightRange')
    ALTER TABLE [dbo].[KPI] WITH CHECK
        ADD CONSTRAINT [CK_KPI_WeightRange] CHECK ([WeightPct] >= 0 AND [WeightPct] <= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_KPI_FloorLessThanCap')
    ALTER TABLE [dbo].[KPI] WITH CHECK
        ADD CONSTRAINT [CK_KPI_FloorLessThanCap] CHECK ([FloorPct] < [CapPct]);

-- 5. Uniqueness & scale indexes for fast multi-branch planning queries
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Perspective_Cycle_Code' AND object_id = OBJECT_ID(N'dbo.Perspective'))
    CREATE UNIQUE INDEX [UX_Perspective_Cycle_Code]
        ON [dbo].[Perspective] ([CycleId], [PerspectiveCode]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_FiscalPeriod_Cycle_Code' AND object_id = OBJECT_ID(N'dbo.FiscalPeriod'))
    CREATE UNIQUE INDEX [UX_FiscalPeriod_Cycle_Code]
        ON [dbo].[FiscalPeriod] ([CycleId], [PeriodCode]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_FiscalPeriod_Cycle_Seq' AND object_id = OBJECT_ID(N'dbo.FiscalPeriod'))
    CREATE INDEX [IX_FiscalPeriod_Cycle_Seq]
        ON [dbo].[FiscalPeriod] ([CycleId], [SequenceNo]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StrategicObjective_Cycle_Status' AND object_id = OBJECT_ID(N'dbo.StrategicObjective'))
    CREATE INDEX [IX_StrategicObjective_Cycle_Status]
        ON [dbo].[StrategicObjective] ([CycleId], [ApprovalStatus])
        INCLUDE ([PerspectiveId], [WeightPct], [OwnerUnitId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPI_Objective_Status' AND object_id = OBJECT_ID(N'dbo.KPI'))
    CREATE INDEX [IX_KPI_Objective_Status]
        ON [dbo].[KPI] ([ObjectiveId], [Status])
        INCLUDE ([PerspectiveId], [WeightPct], [AnnualTargetValue]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPI_Perspective_Status' AND object_id = OBJECT_ID(N'dbo.KPI'))
    CREATE INDEX [IX_KPI_Perspective_Status]
        ON [dbo].[KPI] ([PerspectiveId], [Status])
        WHERE [PerspectiveId] IS NOT NULL;
