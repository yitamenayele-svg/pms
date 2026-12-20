-- 004: Constraints, Indexes, Analytical Views & Stored Procedures (idempotent, GO-free)

-- Unique & Query Indexes
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_OrganizationalUnit_HierarchyPathText' AND object_id = OBJECT_ID(N'dbo.OrganizationalUnit'))
    CREATE UNIQUE INDEX [UX_OrganizationalUnit_HierarchyPathText] ON [dbo].[OrganizationalUnit]([HierarchyPathText]) WHERE [HierarchyPathText] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_JobPosition_PositionCode' AND object_id = OBJECT_ID(N'dbo.JobPosition'))
    CREATE UNIQUE INDEX [UX_JobPosition_PositionCode] ON [dbo].[JobPosition]([PositionCode]) WHERE [PositionCode] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_JobFamily_FamilyCode' AND object_id = OBJECT_ID(N'dbo.JobFamily'))
    CREATE UNIQUE INDEX [UX_JobFamily_FamilyCode] ON [dbo].[JobFamily]([FamilyCode]) WHERE [FamilyCode] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_AspNetUserLink_UserId' AND object_id = OBJECT_ID(N'dbo.AspNetUserLink'))
    CREATE UNIQUE INDEX [UX_AspNetUserLink_UserId] ON [dbo].[AspNetUserLink]([UserId]) WHERE [UserId] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_AspNetUserLink_EmployeeId' AND object_id = OBJECT_ID(N'dbo.AspNetUserLink'))
    CREATE UNIQUE INDEX [UX_AspNetUserLink_EmployeeId] ON [dbo].[AspNetUserLink]([EmployeeId]) WHERE [EmployeeId] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PlanningCycle_FiscalYearLabel' AND object_id = OBJECT_ID(N'dbo.PlanningCycle'))
    CREATE UNIQUE INDEX [UX_PlanningCycle_FiscalYearLabel] ON [dbo].[PlanningCycle]([FiscalYearLabel]) WHERE [FiscalYearLabel] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_IntegrationRegistry_SystemCode' AND object_id = OBJECT_ID(N'dbo.IntegrationRegistry'))
    CREATE UNIQUE INDEX [UX_IntegrationRegistry_SystemCode] ON [dbo].[IntegrationRegistry]([SystemCode]) WHERE [SystemCode] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_EthiopianHoliday_HolidayDate' AND object_id = OBJECT_ID(N'dbo.EthiopianHoliday'))
    CREATE UNIQUE INDEX [UX_EthiopianHoliday_HolidayDate] ON [dbo].[EthiopianHoliday]([HolidayDate]) WHERE [HolidayDate] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_MetricDefinition_KpiId' AND object_id = OBJECT_ID(N'dbo.MetricDefinition'))
    CREATE UNIQUE INDEX [UX_MetricDefinition_KpiId] ON [dbo].[MetricDefinition]([KpiId]) WHERE [KpiId] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ScoreAuditTrail_EventSeq' AND object_id = OBJECT_ID(N'dbo.ScoreAuditTrail'))
    CREATE UNIQUE INDEX [UX_ScoreAuditTrail_EventSeq] ON [dbo].[ScoreAuditTrail]([EventSeq]) WHERE [EventSeq] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_StrategicInitiative_InitiativeCode' AND object_id = OBJECT_ID(N'dbo.StrategicInitiative'))
    CREATE UNIQUE INDEX [UX_StrategicInitiative_InitiativeCode] ON [dbo].[StrategicInitiative]([InitiativeCode]) WHERE [InitiativeCode] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_StrategicTheme_ThemeCode' AND object_id = OBJECT_ID(N'dbo.StrategicTheme'))
    CREATE UNIQUE INDEX [UX_StrategicTheme_ThemeCode] ON [dbo].[StrategicTheme]([ThemeCode]) WHERE [ThemeCode] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_NotificationPreference_UserId_Category' AND object_id = OBJECT_ID(N'dbo.NotificationPreference'))
    CREATE UNIQUE INDEX [UX_NotificationPreference_UserId_Category] ON [dbo].[NotificationPreference]([UserId], [Category]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_RiskKpiLink_RiskId_KpiId' AND object_id = OBJECT_ID(N'dbo.RiskKpiLink'))
    CREATE UNIQUE INDEX [UX_RiskKpiLink_RiskId_KpiId] ON [dbo].[RiskKpiLink]([RiskId], [KpiId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReportExportJob_Status' AND object_id = OBJECT_ID(N'dbo.ReportExportJob'))
    CREATE INDEX [IX_ReportExportJob_Status] ON [dbo].[ReportExportJob]([Status]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReportSubscription_IsActive' AND object_id = OBJECT_ID(N'dbo.ReportSubscription'))
    CREATE INDEX [IX_ReportSubscription_IsActive] ON [dbo].[ReportSubscription]([IsActive]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DataQualityResult_CheckedAtUtc' AND object_id = OBJECT_ID(N'dbo.DataQualityResult'))
    CREATE INDEX [IX_DataQualityResult_CheckedAtUtc] ON [dbo].[DataQualityResult]([CheckedAtUtc]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SurveyInvitation_SurveyId' AND object_id = OBJECT_ID(N'dbo.SurveyInvitation'))
    CREATE INDEX [IX_SurveyInvitation_SurveyId] ON [dbo].[SurveyInvitation]([SurveyId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_JobRunLog_StartedAtUtc' AND object_id = OBJECT_ID(N'dbo.JobRunLog'))
    CREATE INDEX [IX_JobRunLog_StartedAtUtc] ON [dbo].[JobRunLog]([StartedAtUtc]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PlanningCycle_ParentCycleId' AND object_id = OBJECT_ID(N'dbo.PlanningCycle'))
    CREATE INDEX [IX_PlanningCycle_ParentCycleId] ON [dbo].[PlanningCycle]([ParentCycleId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPI_ObjectiveId' AND object_id = OBJECT_ID(N'dbo.KPI'))
    CREATE INDEX [IX_KPI_ObjectiveId] ON [dbo].[KPI]([ObjectiveId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CollaborationComment_EntityType_EntityId' AND object_id = OBJECT_ID(N'dbo.CollaborationComment'))
    CREATE INDEX [IX_CollaborationComment_EntityType_EntityId] ON [dbo].[CollaborationComment]([EntityType], [EntityId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KpiForecast_KpiId_PeriodId' AND object_id = OBJECT_ID(N'dbo.KpiForecast'))
    CREATE INDEX [IX_KpiForecast_KpiId_PeriodId] ON [dbo].[KpiForecast]([KpiId], [PeriodId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceActual_KpiId_PeriodId_SubjectId' AND object_id = OBJECT_ID(N'dbo.PerformanceActual'))
    CREATE INDEX [IX_PerformanceActual_KpiId_PeriodId_SubjectId] ON [dbo].[PerformanceActual]([KpiId], [PeriodId], [SubjectId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StrategicObjective_CycleId_PerspectiveId' AND object_id = OBJECT_ID(N'dbo.StrategicObjective'))
    CREATE INDEX [IX_StrategicObjective_CycleId_PerspectiveId] ON [dbo].[StrategicObjective]([CycleId], [PerspectiveId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrganizationalUnit_Parent' AND object_id = OBJECT_ID(N'dbo.OrganizationalUnit'))
    CREATE INDEX [IX_OrganizationalUnit_Parent] ON [dbo].[OrganizationalUnit]([ParentUnitId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_PrimaryUnit' AND object_id = OBJECT_ID(N'dbo.Employee'))
    CREATE INDEX [IX_Employee_PrimaryUnit] ON [dbo].[Employee]([PrimaryUnitId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_Supervisor' AND object_id = OBJECT_ID(N'dbo.Employee'))
    CREATE INDEX [IX_Employee_Supervisor] ON [dbo].[Employee]([SupervisorEmployeeId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_FiscalPeriod_Cycle_Type' AND object_id = OBJECT_ID(N'dbo.FiscalPeriod'))
    CREATE INDEX [IX_FiscalPeriod_Cycle_Type] ON [dbo].[FiscalPeriod]([CycleId], [PeriodType], [SequenceNo]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ObjectiveCascadingLink_Cycle' AND object_id = OBJECT_ID(N'dbo.ObjectiveCascadingLink'))
    CREATE INDEX [IX_ObjectiveCascadingLink_Cycle] ON [dbo].[ObjectiveCascadingLink]([CycleId], [ParentObjectiveId], [ChildObjectiveId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardSnapshot_Lookup' AND object_id = OBJECT_ID(N'dbo.ScorecardSnapshot'))
    CREATE INDEX [IX_ScorecardSnapshot_Lookup] ON [dbo].[ScorecardSnapshot]([PeriodId], [SubjectType], [SubjectId], [SnapshotVersion]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StrategicRisk_Cycle_Exposure' AND object_id = OBJECT_ID(N'dbo.StrategicRisk'))
    CREATE INDEX [IX_StrategicRisk_Cycle_Exposure] ON [dbo].[StrategicRisk]([CycleId], [ExposureScore] DESC, [Status]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WorkflowInstance_Inbox' AND object_id = OBJECT_ID(N'dbo.WorkflowInstance'))
    CREATE INDEX [IX_WorkflowInstance_Inbox] ON [dbo].[WorkflowInstance]([Status], [CurrentAssigneeUserId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notification_User_Read' AND object_id = OBJECT_ID(N'dbo.Notification'))
    CREATE INDEX [IX_Notification_User_Read] ON [dbo].[Notification]([UserId], [IsRead], [CreatedAtUtc] DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceActual_Status_Period' AND object_id = OBJECT_ID(N'dbo.PerformanceActual'))
    CREATE INDEX [IX_PerformanceActual_Status_Period] ON [dbo].[PerformanceActual]([PeriodId], [Status], [VerificationStatus]);

-- Check Constraints
IF OBJECT_ID(N'dbo.CK_Perspective_Weight', N'C') IS NULL
    ALTER TABLE [dbo].[Perspective] ADD CONSTRAINT [CK_Perspective_Weight] CHECK ([WeightPct] >= 0 AND [WeightPct] <= 100);
IF OBJECT_ID(N'dbo.CK_StrategicObjective_Weight', N'C') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD CONSTRAINT [CK_StrategicObjective_Weight] CHECK ([WeightPct] >= 0 AND [WeightPct] <= 100);
IF OBJECT_ID(N'dbo.CK_KPI_Weight', N'C') IS NULL
    ALTER TABLE [dbo].[KPI] ADD CONSTRAINT [CK_KPI_Weight] CHECK ([WeightPct] >= 0 AND [WeightPct] <= 100);
IF OBJECT_ID(N'dbo.CK_KPI_CapFloor', N'C') IS NULL
    ALTER TABLE [dbo].[KPI] ADD CONSTRAINT [CK_KPI_CapFloor] CHECK ([CapPct] >= [FloorPct] AND [FloorPct] >= 0);
IF OBJECT_ID(N'dbo.CK_StrategicRisk_Matrix', N'C') IS NULL
    ALTER TABLE [dbo].[StrategicRisk] ADD CONSTRAINT [CK_StrategicRisk_Matrix] CHECK ([Likelihood] BETWEEN 1 AND 5 AND [Impact] BETWEEN 1 AND 5);
IF OBJECT_ID(N'dbo.CK_ScorecardSnapshot_FinalScore', N'C') IS NULL
    ALTER TABLE [dbo].[ScorecardSnapshot] ADD CONSTRAINT [CK_ScorecardSnapshot_FinalScore] CHECK ([FinalScore] >= 0);

-- Foreign Key Constraints
IF OBJECT_ID(N'dbo.FK_FiscalPeriod_CycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[FiscalPeriod] ADD CONSTRAINT [FK_FiscalPeriod_CycleId_PlanningCycle] FOREIGN KEY ([CycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_Perspective_CycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[Perspective] ADD CONSTRAINT [FK_Perspective_CycleId_PlanningCycle] FOREIGN KEY ([CycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_Perspective_SourcePerspectiveId_Perspective', N'F') IS NULL
    ALTER TABLE [dbo].[Perspective] ADD CONSTRAINT [FK_Perspective_SourcePerspectiveId_Perspective] FOREIGN KEY ([SourcePerspectiveId]) REFERENCES [dbo].[Perspective]([PerspectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_StrategicObjective_CycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD CONSTRAINT [FK_StrategicObjective_CycleId_PlanningCycle] FOREIGN KEY ([CycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_StrategicObjective_PerspectiveId_Perspective', N'F') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD CONSTRAINT [FK_StrategicObjective_PerspectiveId_Perspective] FOREIGN KEY ([PerspectiveId]) REFERENCES [dbo].[Perspective]([PerspectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_StrategicObjective_OwnerUnitId_OrganizationalUnit', N'F') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD CONSTRAINT [FK_StrategicObjective_OwnerUnitId_OrganizationalUnit] FOREIGN KEY ([OwnerUnitId]) REFERENCES [dbo].[OrganizationalUnit]([UnitId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_StrategicObjective_SourceObjectiveId_StrategicObjective', N'F') IS NULL
    ALTER TABLE [dbo].[StrategicObjective] ADD CONSTRAINT [FK_StrategicObjective_SourceObjectiveId_StrategicObjective] FOREIGN KEY ([SourceObjectiveId]) REFERENCES [dbo].[StrategicObjective]([ObjectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_KPI_ObjectiveId_StrategicObjective', N'F') IS NULL
    ALTER TABLE [dbo].[KPI] ADD CONSTRAINT [FK_KPI_ObjectiveId_StrategicObjective] FOREIGN KEY ([ObjectiveId]) REFERENCES [dbo].[StrategicObjective]([ObjectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_KPI_SourceKpiId_KPI', N'F') IS NULL
    ALTER TABLE [dbo].[KPI] ADD CONSTRAINT [FK_KPI_SourceKpiId_KPI] FOREIGN KEY ([SourceKpiId]) REFERENCES [dbo].[KPI]([KpiId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_KPIFormulaVersion_KpiId_KPI', N'F') IS NULL
    ALTER TABLE [dbo].[KPIFormulaVersion] ADD CONSTRAINT [FK_KPIFormulaVersion_KpiId_KPI] FOREIGN KEY ([KpiId]) REFERENCES [dbo].[KPI]([KpiId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_KPIMilestone_KpiId_KPI', N'F') IS NULL
    ALTER TABLE [dbo].[KPIMilestone] ADD CONSTRAINT [FK_KPIMilestone_KpiId_KPI] FOREIGN KEY ([KpiId]) REFERENCES [dbo].[KPI]([KpiId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ObjectiveCascadingLink_CycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD CONSTRAINT [FK_ObjectiveCascadingLink_CycleId_PlanningCycle] FOREIGN KEY ([CycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ObjectiveCascadingLink_ParentObjectiveId_StrategicObjective', N'F') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD CONSTRAINT [FK_ObjectiveCascadingLink_ParentObjectiveId_StrategicObjective] FOREIGN KEY ([ParentObjectiveId]) REFERENCES [dbo].[StrategicObjective]([ObjectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ObjectiveCascadingLink_ChildObjectiveId_StrategicObjective', N'F') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD CONSTRAINT [FK_ObjectiveCascadingLink_ChildObjectiveId_StrategicObjective] FOREIGN KEY ([ChildObjectiveId]) REFERENCES [dbo].[StrategicObjective]([ObjectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_PerformanceActual_KpiId_KPI', N'F') IS NULL
    ALTER TABLE [dbo].[PerformanceActual] ADD CONSTRAINT [FK_PerformanceActual_KpiId_KPI] FOREIGN KEY ([KpiId]) REFERENCES [dbo].[KPI]([KpiId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_PerformanceActual_PeriodId_FiscalPeriod', N'F') IS NULL
    ALTER TABLE [dbo].[PerformanceActual] ADD CONSTRAINT [FK_PerformanceActual_PeriodId_FiscalPeriod] FOREIGN KEY ([PeriodId]) REFERENCES [dbo].[FiscalPeriod]([PeriodId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_OperationalTask_UnitId_OrganizationalUnit', N'F') IS NULL
    ALTER TABLE [dbo].[OperationalTask] ADD CONSTRAINT [FK_OperationalTask_UnitId_OrganizationalUnit] FOREIGN KEY ([UnitId]) REFERENCES [dbo].[OrganizationalUnit]([UnitId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_EvidenceDocument_ActualId_PerformanceActual', N'F') IS NULL
    ALTER TABLE [dbo].[EvidenceDocument] ADD CONSTRAINT [FK_EvidenceDocument_ActualId_PerformanceActual] FOREIGN KEY ([ActualId]) REFERENCES [dbo].[PerformanceActual]([ActualId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_EvidenceCustodyLog_EvidenceId_EvidenceDocument', N'F') IS NULL
    ALTER TABLE [dbo].[EvidenceCustodyLog] ADD CONSTRAINT [FK_EvidenceCustodyLog_EvidenceId_EvidenceDocument] FOREIGN KEY ([EvidenceId]) REFERENCES [dbo].[EvidenceDocument]([EvidenceId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ScorecardSnapshot_CycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[ScorecardSnapshot] ADD CONSTRAINT [FK_ScorecardSnapshot_CycleId_PlanningCycle] FOREIGN KEY ([CycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ScorecardSnapshot_PeriodId_FiscalPeriod', N'F') IS NULL
    ALTER TABLE [dbo].[ScorecardSnapshot] ADD CONSTRAINT [FK_ScorecardSnapshot_PeriodId_FiscalPeriod] FOREIGN KEY ([PeriodId]) REFERENCES [dbo].[FiscalPeriod]([PeriodId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_SnapshotKpiLine_SnapshotId_ScorecardSnapshot', N'F') IS NULL
    ALTER TABLE [dbo].[SnapshotKpiLine] ADD CONSTRAINT [FK_SnapshotKpiLine_SnapshotId_ScorecardSnapshot] FOREIGN KEY ([SnapshotId]) REFERENCES [dbo].[ScorecardSnapshot]([SnapshotId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_CompetencyItem_FrameworkId_CompetencyFramework', N'F') IS NULL
    ALTER TABLE [dbo].[CompetencyItem] ADD CONSTRAINT [FK_CompetencyItem_FrameworkId_CompetencyFramework] FOREIGN KEY ([FrameworkId]) REFERENCES [dbo].[CompetencyFramework]([FrameworkId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_CalibrationAdjustment_SessionId_CalibrationSession', N'F') IS NULL
    ALTER TABLE [dbo].[CalibrationAdjustment] ADD CONSTRAINT [FK_CalibrationAdjustment_SessionId_CalibrationSession] FOREIGN KEY ([SessionId]) REFERENCES [dbo].[CalibrationSession]([SessionId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ImprovementPlanAction_PipId_ImprovementPlan', N'F') IS NULL
    ALTER TABLE [dbo].[ImprovementPlanAction] ADD CONSTRAINT [FK_ImprovementPlanAction_PipId_ImprovementPlan] FOREIGN KEY ([PipId]) REFERENCES [dbo].[ImprovementPlan]([PipId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_WorkflowActionLog_WorkflowInstanceId_WorkflowInstance', N'F') IS NULL
    ALTER TABLE [dbo].[WorkflowActionLog] ADD CONSTRAINT [FK_WorkflowActionLog_WorkflowInstanceId_WorkflowInstance] FOREIGN KEY ([WorkflowInstanceId]) REFERENCES [dbo].[WorkflowInstance]([WorkflowInstanceId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_InitiativeMilestone_InitiativeId_StrategicInitiative', N'F') IS NULL
    ALTER TABLE [dbo].[InitiativeMilestone] ADD CONSTRAINT [FK_InitiativeMilestone_InitiativeId_StrategicInitiative] FOREIGN KEY ([InitiativeId]) REFERENCES [dbo].[StrategicInitiative]([InitiativeId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_InitiativeObjectiveLink_InitiativeId_StrategicInitiative', N'F') IS NULL
    ALTER TABLE [dbo].[InitiativeObjectiveLink] ADD CONSTRAINT [FK_InitiativeObjectiveLink_InitiativeId_StrategicInitiative] FOREIGN KEY ([InitiativeId]) REFERENCES [dbo].[StrategicInitiative]([InitiativeId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_InitiativeObjectiveLink_ObjectiveId_StrategicObjective', N'F') IS NULL
    ALTER TABLE [dbo].[InitiativeObjectiveLink] ADD CONSTRAINT [FK_InitiativeObjectiveLink_ObjectiveId_StrategicObjective] FOREIGN KEY ([ObjectiveId]) REFERENCES [dbo].[StrategicObjective]([ObjectiveId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_ActionPlanItem_ActionPlanId_ActionPlan', N'F') IS NULL
    ALTER TABLE [dbo].[ActionPlanItem] ADD CONSTRAINT [FK_ActionPlanItem_ActionPlanId_ActionPlan] FOREIGN KEY ([ActionPlanId]) REFERENCES [dbo].[ActionPlan]([ActionPlanId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_RiskKpiLink_RiskId_StrategicRisk', N'F') IS NULL
    ALTER TABLE [dbo].[RiskKpiLink] ADD CONSTRAINT [FK_RiskKpiLink_RiskId_StrategicRisk] FOREIGN KEY ([RiskId]) REFERENCES [dbo].[StrategicRisk]([RiskId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_RiskKpiLink_KpiId_KPI', N'F') IS NULL
    ALTER TABLE [dbo].[RiskKpiLink] ADD CONSTRAINT [FK_RiskKpiLink_KpiId_KPI] FOREIGN KEY ([KpiId]) REFERENCES [dbo].[KPI]([KpiId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_StrategicPlanCloneLog_SourceCycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[StrategicPlanCloneLog] ADD CONSTRAINT [FK_StrategicPlanCloneLog_SourceCycleId_PlanningCycle] FOREIGN KEY ([SourceCycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_StrategicPlanCloneLog_TargetCycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[StrategicPlanCloneLog] ADD CONSTRAINT [FK_StrategicPlanCloneLog_TargetCycleId_PlanningCycle] FOREIGN KEY ([TargetCycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_PlanningCycle_ParentCycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[PlanningCycle] ADD CONSTRAINT [FK_PlanningCycle_ParentCycleId_PlanningCycle] FOREIGN KEY ([ParentCycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_PlanningCycle_SourceCycleId_PlanningCycle', N'F') IS NULL
    ALTER TABLE [dbo].[PlanningCycle] ADD CONSTRAINT [FK_PlanningCycle_SourceCycleId_PlanningCycle] FOREIGN KEY ([SourceCycleId]) REFERENCES [dbo].[PlanningCycle]([CycleId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_KeyResult_OkrId_Okr', N'F') IS NULL
    ALTER TABLE [dbo].[KeyResult] ADD CONSTRAINT [FK_KeyResult_OkrId_Okr] FOREIGN KEY ([OkrId]) REFERENCES [dbo].[Okr]([OkrId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_CascadeAllocation_SessionId_CascadeSession', N'F') IS NULL
    ALTER TABLE [dbo].[CascadeAllocation] ADD CONSTRAINT [FK_CascadeAllocation_SessionId_CascadeSession] FOREIGN KEY ([SessionId]) REFERENCES [dbo].[CascadeSession]([SessionId]) ON DELETE NO ACTION;
IF OBJECT_ID(N'dbo.FK_CascadeAllocation_KpiId_KPI', N'F') IS NULL
    ALTER TABLE [dbo].[CascadeAllocation] ADD CONSTRAINT [FK_CascadeAllocation_KpiId_KPI] FOREIGN KEY ([KpiId]) REFERENCES [dbo].[KPI]([KpiId]) ON DELETE NO ACTION;


-- Analytical Views & Stored Procedures (dynamic EXEC avoids GO separators)
IF OBJECT_ID(N'dbo.vw_ExecutiveKpiSummary', N'V') IS NOT NULL DROP VIEW [dbo].[vw_ExecutiveKpiSummary];
EXEC(N'
CREATE VIEW [dbo].[vw_ExecutiveKpiSummary] AS
SELECT
    c.[CycleId],
    c.[FiscalYearLabel],
    c.[PlanType],
    c.[Status] AS [CycleStatus],
    p.[PerspectiveId],
    p.[PerspectiveCode],
    p.[NameEn] AS [PerspectiveName],
    p.[WeightPct] AS [PerspectiveWeightPct],
    o.[ObjectiveId],
    o.[ObjectiveCode],
    o.[TitleEn] AS [ObjectiveTitle],
    o.[OwnerUnitId],
    k.[KpiId],
    k.[KpiCode],
    k.[NameEn] AS [KpiName],
    k.[Direction],
    k.[AccumulationMethod],
    k.[MeasurementFrequency],
    k.[WeightPct] AS [KpiWeightPct],
    k.[AnnualTargetValue],
    k.[CapPct],
    k.[FloorPct],
    k.[Status] AS [KpiStatus]
FROM [dbo].[KPI] k
INNER JOIN [dbo].[StrategicObjective] o ON k.[ObjectiveId] = o.[ObjectiveId]
INNER JOIN [dbo].[Perspective] p ON o.[PerspectiveId] = p.[PerspectiveId]
INNER JOIN [dbo].[PlanningCycle] c ON o.[CycleId] = c.[CycleId];
');

IF OBJECT_ID(N'dbo.vw_UnitScorecardLatest', N'V') IS NOT NULL DROP VIEW [dbo].[vw_UnitScorecardLatest];
EXEC(N'
CREATE VIEW [dbo].[vw_UnitScorecardLatest] AS
WITH Ranked AS (
    SELECT
        s.*,
        ROW_NUMBER() OVER (PARTITION BY s.[CycleId], s.[PeriodId], s.[SubjectId] ORDER BY s.[SnapshotVersion] DESC, s.[FinalizedAtUtc] DESC) AS [rn]
    FROM [dbo].[ScorecardSnapshot] s
    WHERE s.[SubjectType] = N''UNIT''
)
SELECT
    r.[SnapshotId], r.[CycleId], r.[PeriodId], r.[SubjectId] AS [UnitId],
    u.[UnitCode], u.[NameEn] AS [UnitName], u.[LevelStage],
    r.[FinalScore], r.[FinalRating], r.[CompletenessPct], r.[FinalizedAtUtc]
FROM Ranked r
INNER JOIN [dbo].[OrganizationalUnit] u ON r.[SubjectId] = u.[UnitId]
WHERE r.[rn] = 1;
');

IF OBJECT_ID(N'dbo.sp_GetSubtreeUnitIds', N'P') IS NOT NULL DROP PROCEDURE [dbo].[sp_GetSubtreeUnitIds];
EXEC(N'
CREATE PROCEDURE [dbo].[sp_GetSubtreeUnitIds]
    @RootUnitId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    WITH Tree AS (
        SELECT [UnitId], [ParentUnitId], [UnitCode], [NameEn], [LevelStage]
        FROM [dbo].[OrganizationalUnit]
        WHERE [UnitId] = @RootUnitId
        UNION ALL
        SELECT c.[UnitId], c.[ParentUnitId], c.[UnitCode], c.[NameEn], c.[LevelStage]
        FROM [dbo].[OrganizationalUnit] c
        INNER JOIN Tree t ON c.[ParentUnitId] = t.[UnitId]
    )
    SELECT [UnitId], [ParentUnitId], [UnitCode], [NameEn], [LevelStage] FROM Tree;
END;
');

IF OBJECT_ID(N'dbo.sp_RefreshUnitPerformanceSummary', N'P') IS NOT NULL DROP PROCEDURE [dbo].[sp_RefreshUnitPerformanceSummary];
EXEC(N'
CREATE PROCEDURE [dbo].[sp_RefreshUnitPerformanceSummary]
    @CycleId UNIQUEIDENTIFIER,
    @PeriodId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM [dbo].[UnitPerformanceSummary] WHERE [CycleId] = @CycleId AND [PeriodId] = @PeriodId;

    INSERT INTO [dbo].[UnitPerformanceSummary]
        ([SummaryId], [UnitId], [PeriodId], [CycleId], [PerspectiveId], [AvgAchievementPct], [AvgFinalScore], [KpiLineCount], [EmployeeCount], [RefreshedAtUtc])
    SELECT
        NEWID(),
        o.[OwnerUnitId],
        @PeriodId,
        @CycleId,
        o.[PerspectiveId],
        AVG(COALESCE(pa.[AchievementPct], 0)),
        AVG(COALESCE(ss.[FinalScore], COALESCE(pa.[AchievementPct], 0))),
        COUNT(DISTINCT k.[KpiId]),
        (SELECT COUNT(*) FROM [dbo].[Employee] e WHERE e.[PrimaryUnitId] = o.[OwnerUnitId]),
        SYSUTCDATETIMEOFFSET()
    FROM [dbo].[StrategicObjective] o
    INNER JOIN [dbo].[KPI] k ON k.[ObjectiveId] = o.[ObjectiveId]
    LEFT JOIN [dbo].[PerformanceActual] pa ON pa.[KpiId] = k.[KpiId] AND pa.[PeriodId] = @PeriodId AND pa.[Status] = N''APPROVED''
    LEFT JOIN [dbo].[ScorecardSnapshot] ss ON ss.[SubjectId] = o.[OwnerUnitId] AND ss.[PeriodId] = @PeriodId AND ss.[SubjectType] = N''UNIT''
    WHERE o.[CycleId] = @CycleId
    GROUP BY o.[OwnerUnitId], o.[PerspectiveId];
END;
');

