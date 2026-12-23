-- Migration 013: Phase 6 — KPI Variance Alerts, Governed PIPs & Production Readiness Indexes
-- Idempotent, GO-free, additive only (zero drops / zero destructive changes).

-- 1. Extend dbo.ImprovementPlan with closure outcome, audit & lifecycle columns
IF COL_LENGTH(N'dbo.ImprovementPlan', N'ClosureReason') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] ADD [ClosureReason] NVARCHAR(1000) NULL;

IF COL_LENGTH(N'dbo.ImprovementPlan', N'ClosureOutcome') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] ADD [ClosureOutcome] NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.ImprovementPlan', N'ClosedBy') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] ADD [ClosedBy] NVARCHAR(128) NULL;

IF COL_LENGTH(N'dbo.ImprovementPlan', N'ClosedAtUtc') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] ADD [ClosedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.ImprovementPlan', N'Notes') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] ADD [Notes] NVARCHAR(2000) NULL;

IF COL_LENGTH(N'dbo.ImprovementPlan', N'ModifiedAtUtc') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] ADD [ModifiedAtUtc] DATETIMEOFFSET NULL;

-- 2. Extend dbo.ImprovementPlanAction with coaching description, completion timestamp & notes
IF COL_LENGTH(N'dbo.ImprovementPlanAction', N'Description') IS NULL
    ALTER TABLE [dbo].[ImprovementPlanAction] ADD [Description] NVARCHAR(2000) NULL;

IF COL_LENGTH(N'dbo.ImprovementPlanAction', N'CompletedAtUtc') IS NULL
    ALTER TABLE [dbo].[ImprovementPlanAction] ADD [CompletedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.ImprovementPlanAction', N'Notes') IS NULL
    ALTER TABLE [dbo].[ImprovementPlanAction] ADD [Notes] NVARCHAR(1000) NULL;

-- 3. Extend dbo.AlertRule with structured threshold policy columns
IF COL_LENGTH(N'dbo.AlertRule', N'WatchFloorPct') IS NULL
    ALTER TABLE [dbo].[AlertRule] ADD [WatchFloorPct] DECIMAL(6,2) NULL;

IF COL_LENGTH(N'dbo.AlertRule', N'CriticalFloorPct') IS NULL
    ALTER TABLE [dbo].[AlertRule] ADD [CriticalFloorPct] DECIMAL(6,2) NULL;

IF COL_LENGTH(N'dbo.AlertRule', N'MaxRegressionDropPts') IS NULL
    ALTER TABLE [dbo].[AlertRule] ADD [MaxRegressionDropPts] DECIMAL(6,2) NULL;

IF COL_LENGTH(N'dbo.AlertRule', N'LastEvaluatedAtUtc') IS NULL
    ALTER TABLE [dbo].[AlertRule] ADD [LastEvaluatedAtUtc] DATETIMEOFFSET NULL;

-- 4. Governance CHECK constraints (validated safely against existing rows via WITH NOCHECK fallback not used; standard additive)
IF OBJECT_ID(N'dbo.CK_ImprovementPlan_Status', N'C') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] WITH CHECK ADD CONSTRAINT [CK_ImprovementPlan_Status]
        CHECK ([Status] IN (N'OPEN', N'IN_PROGRESS', N'UNDER_REVIEW', N'CLOSED', N'CANCELLED'));

IF OBJECT_ID(N'dbo.CK_ImprovementPlan_TriggerScoreRange', N'C') IS NULL
    ALTER TABLE [dbo].[ImprovementPlan] WITH CHECK ADD CONSTRAINT [CK_ImprovementPlan_TriggerScoreRange]
        CHECK ([TriggerScore] >= 0 AND [TriggerScore] <= 200);

IF OBJECT_ID(N'dbo.CK_ImprovementPlanAction_CompletionRange', N'C') IS NULL
    ALTER TABLE [dbo].[ImprovementPlanAction] WITH CHECK ADD CONSTRAINT [CK_ImprovementPlanAction_CompletionRange]
        CHECK ([CompletionPct] >= 0 AND [CompletionPct] <= 100);

IF OBJECT_ID(N'dbo.CK_ImprovementPlanAction_Status', N'C') IS NULL
    ALTER TABLE [dbo].[ImprovementPlanAction] WITH CHECK ADD CONSTRAINT [CK_ImprovementPlanAction_Status]
        CHECK ([Status] IN (N'OPEN', N'IN_PROGRESS', N'COMPLETED', N'CANCELLED'));

IF OBJECT_ID(N'dbo.CK_AlertRule_Severity', N'C') IS NULL
    ALTER TABLE [dbo].[AlertRule] WITH CHECK ADD CONSTRAINT [CK_AlertRule_Severity]
        CHECK ([Severity] IN (N'Info', N'Warning', N'Critical', N'INFO', N'WARNING', N'CRITICAL'));

-- 5. Scale & operational observability indexes (8,000+ employee readiness)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImprovementPlan_Employee_Status' AND object_id = OBJECT_ID(N'dbo.ImprovementPlan'))
    CREATE INDEX [IX_ImprovementPlan_Employee_Status]
        ON [dbo].[ImprovementPlan] ([EmployeeId], [Status])
        INCLUDE ([ManagerEmployeeId], [DueDateUtc], [TriggerScore], [SnapshotId], [KpiId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImprovementPlan_Manager_Status' AND object_id = OBJECT_ID(N'dbo.ImprovementPlan'))
    CREATE INDEX [IX_ImprovementPlan_Manager_Status]
        ON [dbo].[ImprovementPlan] ([ManagerEmployeeId], [Status], [DueDateUtc]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImprovementPlanAction_Pip_Status' AND object_id = OBJECT_ID(N'dbo.ImprovementPlanAction'))
    CREATE INDEX [IX_ImprovementPlanAction_Pip_Status]
        ON [dbo].[ImprovementPlanAction] ([PipId], [Status])
        INCLUDE ([CompletionPct], [DueDateUtc]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notification_User_Read_Created' AND object_id = OBJECT_ID(N'dbo.Notification'))
    CREATE INDEX [IX_Notification_User_Read_Created]
        ON [dbo].[Notification] ([UserId], [IsRead], [CreatedAtUtc] DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TransactionalOutbox_Status_NextAttempt' AND object_id = OBJECT_ID(N'dbo.TransactionalOutbox'))
    CREATE INDEX [IX_TransactionalOutbox_Status_NextAttempt]
        ON [dbo].[TransactionalOutbox] ([DispatchStatus], [NextAttemptAtUtc], [OccurredAtUtc]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_JobRunLog_JobCode_Started' AND object_id = OBJECT_ID(N'dbo.JobRunLog'))
    CREATE INDEX [IX_JobRunLog_JobCode_Started]
        ON [dbo].[JobRunLog] ([JobCode], [StartedAtUtc] DESC)
        INCLUDE ([Status], [CompletedAtUtc]);
