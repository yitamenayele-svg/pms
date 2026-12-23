-- =============================================================================
-- Migration 010: Phase 3 — Target Cascading & Multi-Branch Allocation Governance
-- Adds workflow/audit columns, integrity CHECK constraints, and scale indexes
-- to dbo.ObjectiveCascadingLink.
-- Idempotent, GO-free SQL Server migration (matches EpmsDbContext entity names).
-- =============================================================================

-- 1. ObjectiveCascadingLink governance & approval audit columns
IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'SubmittedBy') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [SubmittedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'SubmittedAtUtc') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [SubmittedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'ApprovedBy') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [ApprovedBy] NVARCHAR(256) NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'ApprovedAtUtc') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [ApprovedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'ReturnedReason') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [ReturnedReason] NVARCHAR(500) NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'ModifiedAtUtc') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [ModifiedAtUtc] DATETIMEOFFSET NULL;

-- 2. Integrity CHECK constraints (guarded with IF NOT EXISTS so re-runs stay idempotent)
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ObjectiveCascadingLink_NoSelfLink')
    ALTER TABLE [dbo].[ObjectiveCascadingLink] WITH CHECK
        ADD CONSTRAINT [CK_ObjectiveCascadingLink_NoSelfLink]
        CHECK ([ParentObjectiveId] <> [ChildObjectiveId]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ObjectiveCascadingLink_WeightRange')
    ALTER TABLE [dbo].[ObjectiveCascadingLink] WITH CHECK
        ADD CONSTRAINT [CK_ObjectiveCascadingLink_WeightRange]
        CHECK ([ContributionWeightPct] >= 0 AND [ContributionWeightPct] <= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ObjectiveCascadingLink_ShareRange')
    ALTER TABLE [dbo].[ObjectiveCascadingLink] WITH CHECK
        ADD CONSTRAINT [CK_ObjectiveCascadingLink_ShareRange]
        CHECK ([AllocationSharePct] IS NULL OR ([AllocationSharePct] >= 0 AND [AllocationSharePct] <= 100));

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ObjectiveCascadingLink_TargetNonNegative')
    ALTER TABLE [dbo].[ObjectiveCascadingLink] WITH CHECK
        ADD CONSTRAINT [CK_ObjectiveCascadingLink_TargetNonNegative]
        CHECK ([AllocatedTargetValue] IS NULL OR [AllocatedTargetValue] >= 0);

-- 3. Scale & reconciliation indexes for multi-branch cascading queries
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ObjectiveCascadingLink_Cycle_Status' AND object_id = OBJECT_ID(N'dbo.ObjectiveCascadingLink'))
    CREATE INDEX [IX_ObjectiveCascadingLink_Cycle_Status]
        ON [dbo].[ObjectiveCascadingLink] ([CycleId], [ApprovalStatus])
        INCLUDE ([PerspectiveId], [ParentObjectiveId], [ChildObjectiveId], [ParentKpiId], [ContributionWeightPct], [AllocatedTargetValue], [AllocationSharePct]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ObjectiveCascadingLink_ParentKpi' AND object_id = OBJECT_ID(N'dbo.ObjectiveCascadingLink'))
    CREATE INDEX [IX_ObjectiveCascadingLink_ParentKpi]
        ON [dbo].[ObjectiveCascadingLink] ([CycleId], [ParentKpiId])
        WHERE [ParentKpiId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ObjectiveCascadingLink_ChildObj' AND object_id = OBJECT_ID(N'dbo.ObjectiveCascadingLink'))
    CREATE INDEX [IX_ObjectiveCascadingLink_ChildObj]
        ON [dbo].[ObjectiveCascadingLink] ([CycleId], [ChildObjectiveId], [ApprovalStatus]);
