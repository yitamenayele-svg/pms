-- 005: Cascading Plan Hierarchy, Selective Cloning Audit & Risk-KPI Links (idempotent, GO-free)

IF OBJECT_ID(N'dbo.RiskKpiLink', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[RiskKpiLink] (
    [LinkId] UNIQUEIDENTIFIER NOT NULL,
    [RiskId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [ImpactSeverity] NVARCHAR(256) NOT NULL,
    [MitigationNote] NVARCHAR(MAX) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_RiskKpiLink] PRIMARY KEY ([LinkId])
);
END;

IF OBJECT_ID(N'dbo.StrategicPlanCloneLog', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[StrategicPlanCloneLog] (
    [CloneId] UNIQUEIDENTIFIER NOT NULL,
    [SourceCycleId] UNIQUEIDENTIFIER NOT NULL,
    [TargetCycleId] UNIQUEIDENTIFIER NOT NULL,
    [CloneMode] NVARCHAR(256) NOT NULL,
    [ClonedPerspectivesCount] INT NOT NULL,
    [ClonedObjectivesCount] INT NOT NULL,
    [ClonedKpisCount] INT NOT NULL,
    [PreserveWeights] BIT NOT NULL,
    [TargetAdjustmentPct] DECIMAL(18,6) NOT NULL,
    [SelectionSummaryJson] NVARCHAR(MAX) NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_StrategicPlanCloneLog] PRIMARY KEY ([CloneId])
);
END;

IF COL_LENGTH(N'dbo.PlanningCycle', N'ParentCycleId') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [ParentCycleId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'SourceCycleId') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [SourceCycleId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'PlanCode') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [PlanCode] NVARCHAR(256) NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'PlanType') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [PlanType] NVARCHAR(100) NOT NULL DEFAULT N'STRATEGIC_PLAN';
IF COL_LENGTH(N'dbo.PlanningCycle', N'OwnerUnitId') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [OwnerUnitId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'Description') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [Description] NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'VersionNo') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [VersionNo] INT NOT NULL DEFAULT 1;
IF COL_LENGTH(N'dbo.PlanningCycle', N'ApprovedBy') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [ApprovedBy] NVARCHAR(256) NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'ApprovedAtUtc') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [ApprovedAtUtc] DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'ActivatedAtUtc') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [ActivatedAtUtc] DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.PlanningCycle', N'ClosedAtUtc') IS NULL ALTER TABLE [dbo].[PlanningCycle] ADD [ClosedAtUtc] DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.Perspective', N'SourcePerspectiveId') IS NULL ALTER TABLE [dbo].[Perspective] ADD [SourcePerspectiveId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Perspective', N'IsInheritedConfig') IS NULL ALTER TABLE [dbo].[Perspective] ADD [IsInheritedConfig] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.Perspective', N'IsLocallyOverridden') IS NULL ALTER TABLE [dbo].[Perspective] ADD [IsLocallyOverridden] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.StrategicObjective', N'SourceObjectiveId') IS NULL ALTER TABLE [dbo].[StrategicObjective] ADD [SourceObjectiveId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StrategicObjective', N'OwnerEmployeeId') IS NULL ALTER TABLE [dbo].[StrategicObjective] ADD [OwnerEmployeeId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StrategicObjective', N'IsInheritedConfig') IS NULL ALTER TABLE [dbo].[StrategicObjective] ADD [IsInheritedConfig] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.StrategicObjective', N'IsLocallyOverridden') IS NULL ALTER TABLE [dbo].[StrategicObjective] ADD [IsLocallyOverridden] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.KPI', N'Category') IS NULL ALTER TABLE [dbo].[KPI] ADD [Category] NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.KPI', N'IsLeadingIndicator') IS NULL ALTER TABLE [dbo].[KPI] ADD [IsLeadingIndicator] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.KPI', N'OwnerUnitId') IS NULL ALTER TABLE [dbo].[KPI] ADD [OwnerUnitId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.KPI', N'OwnerEmployeeId') IS NULL ALTER TABLE [dbo].[KPI] ADD [OwnerEmployeeId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.KPI', N'SourceKpiId') IS NULL ALTER TABLE [dbo].[KPI] ADD [SourceKpiId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.KPI', N'IsInheritedConfig') IS NULL ALTER TABLE [dbo].[KPI] ADD [IsInheritedConfig] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.KPI', N'IsLocallyOverridden') IS NULL ALTER TABLE [dbo].[KPI] ADD [IsLocallyOverridden] BIT NOT NULL DEFAULT 0;
IF COL_LENGTH(N'dbo.StrategicRisk', N'CycleId') IS NULL ALTER TABLE [dbo].[StrategicRisk] ADD [CycleId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StrategicRisk', N'OwnerUnitId') IS NULL ALTER TABLE [dbo].[StrategicRisk] ADD [OwnerUnitId] UNIQUEIDENTIFIER NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_RiskKpiLink_RiskId_KpiId' AND object_id = OBJECT_ID(N'dbo.RiskKpiLink'))
    CREATE UNIQUE INDEX [UX_RiskKpiLink_RiskId_KpiId] ON [dbo].[RiskKpiLink]([RiskId], [KpiId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PlanningCycle_ParentCycleId' AND object_id = OBJECT_ID(N'dbo.PlanningCycle'))
    CREATE INDEX [IX_PlanningCycle_ParentCycleId] ON [dbo].[PlanningCycle]([ParentCycleId]);
