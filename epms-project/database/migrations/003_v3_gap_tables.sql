-- 003: Operational Governance, Cascade, Scoring & Close Tables (idempotent, GO-free)

IF OBJECT_ID(N'dbo.Branch', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Branch] (
    [BranchId] UNIQUEIDENTIFIER NOT NULL,
    [BranchCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [RegionCode] NVARCHAR(100) NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [CostCenterCode] NVARCHAR(100) NULL,
    [Address] NVARCHAR(256) NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_Branch] PRIMARY KEY ([BranchId])
);
END;

IF OBJECT_ID(N'dbo.UnitManagerHistory', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[UnitManagerHistory] (
    [HistoryId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NULL,
    [EffectiveFrom] DATETIME2 NOT NULL,
    [EffectiveTo] DATETIME2 NULL,
    [AppointedBy] NVARCHAR(256) NULL,
    [Reason] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_UnitManagerHistory] PRIMARY KEY ([HistoryId])
);
END;

IF OBJECT_ID(N'dbo.OrgHierarchySnapshot', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[OrgHierarchySnapshot] (
    [SnapshotId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [CapturedAtUtc] DATETIMEOFFSET NOT NULL,
    [CapturedBy] NVARCHAR(256) NULL,
    [UnitCount] INT NOT NULL,
    [SnapshotHash] NVARCHAR(256) NULL,
    [Notes] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_OrgHierarchySnapshot] PRIMARY KEY ([SnapshotId])
);
END;

IF OBJECT_ID(N'dbo.OrgHierarchySnapshotNode', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[OrgHierarchySnapshotNode] (
    [NodeId] UNIQUEIDENTIFIER NOT NULL,
    [SnapshotId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [ParentUnitId] UNIQUEIDENTIFIER NULL,
    [HierarchyPathText] NVARCHAR(MAX) NOT NULL,
    [LevelStage] TINYINT NOT NULL,
    [UnitCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NULL,
    [BranchId] UNIQUEIDENTIFIER NULL,
    [EffectiveFrom] DATETIME2 NULL,
    [EffectiveTo] DATETIME2 NULL,
    CONSTRAINT [PK_OrgHierarchySnapshotNode] PRIMARY KEY ([NodeId])
);
END;

IF OBJECT_ID(N'dbo.OrganizationalChangeEvent', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[OrganizationalChangeEvent] (
    [EventId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NULL,
    [EmployeeId] UNIQUEIDENTIFIER NULL,
    [ChangeType] NVARCHAR(100) NOT NULL,
    [OldValue] NVARCHAR(256) NULL,
    [NewValue] NVARCHAR(256) NULL,
    [EffectiveAtUtc] DATETIMEOFFSET NOT NULL,
    [Reason] NVARCHAR(MAX) NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_OrganizationalChangeEvent] PRIMARY KEY ([EventId])
);
END;

IF OBJECT_ID(N'dbo.CascadeSession', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CascadeSession] (
    [SessionId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [SessionCode] NVARCHAR(100) NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [InitiatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [Notes] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CascadeSession] PRIMARY KEY ([SessionId])
);
END;

IF OBJECT_ID(N'dbo.KpiPeriodTarget', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KpiPeriodTarget] (
    [PeriodTargetId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [TargetValue] DECIMAL(18,6) NULL,
    [BaselineValue] DECIMAL(18,6) NULL,
    [TargetKind] NVARCHAR(100) NOT NULL,
    [SourceAllocationId] UNIQUEIDENTIFIER NULL,
    [VersionNo] INT NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_KpiPeriodTarget] PRIMARY KEY ([PeriodTargetId])
);
END;

IF OBJECT_ID(N'dbo.CascadeAllocation', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CascadeAllocation] (
    [AllocationId] UNIQUEIDENTIFIER NOT NULL,
    [SessionId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [ParentTargetId] UNIQUEIDENTIFIER NULL,
    [ParentSubjectType] NVARCHAR(100) NULL,
    [ParentSubjectId] UNIQUEIDENTIFIER NULL,
    [ChildSubjectType] NVARCHAR(100) NOT NULL,
    [ChildSubjectId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [AllocationRule] NVARCHAR(256) NOT NULL,
    [SharePct] DECIMAL(9,4) NOT NULL,
    [WeightValue] DECIMAL(18,6) NULL,
    [AllocatedTargetValue] DECIMAL(18,6) NULL,
    [ResidualTargetValue] DECIMAL(18,6) NULL,
    [SharedKpiFlag] BIT NOT NULL,
    [ContributionPct] DECIMAL(9,4) NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_CascadeAllocation] PRIMARY KEY ([AllocationId])
);
END;

IF OBJECT_ID(N'dbo.TargetAllocationHistory', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[TargetAllocationHistory] (
    [HistoryId] UNIQUEIDENTIFIER NOT NULL,
    [AllocationId] UNIQUEIDENTIFIER NOT NULL,
    [Action] NVARCHAR(256) NOT NULL,
    [BeforeJson] NVARCHAR(MAX) NULL,
    [AfterJson] NVARCHAR(MAX) NULL,
    [ChangedBy] NVARCHAR(256) NOT NULL,
    [ChangedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_TargetAllocationHistory] PRIMARY KEY ([HistoryId])
);
END;

IF OBJECT_ID(N'dbo.CascadeApproval', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CascadeApproval] (
    [ApprovalId] UNIQUEIDENTIFIER NOT NULL,
    [SessionId] UNIQUEIDENTIFIER NOT NULL,
    [AllocationId] UNIQUEIDENTIFIER NULL,
    [ApproverUserId] NVARCHAR(256) NOT NULL,
    [Decision] NVARCHAR(256) NOT NULL,
    [Comments] NVARCHAR(MAX) NULL,
    [DecidedAtUtc] DATETIMEOFFSET NOT NULL,
    [SequenceNo] INT NOT NULL,
    CONSTRAINT [PK_CascadeApproval] PRIMARY KEY ([ApprovalId])
);
END;

IF OBJECT_ID(N'dbo.CascadeImpactAnalysis', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CascadeImpactAnalysis] (
    [AnalysisId] UNIQUEIDENTIFIER NOT NULL,
    [SessionId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [BaselineTargetValue] DECIMAL(18,6) NULL,
    [ProjectedTargetValue] DECIMAL(18,6) NULL,
    [VariancePct] DECIMAL(9,4) NULL,
    [ImpactJson] NVARCHAR(MAX) NULL,
    [GeneratedBy] NVARCHAR(256) NULL,
    [GeneratedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_CascadeImpactAnalysis] PRIMARY KEY ([AnalysisId])
);
END;

IF OBJECT_ID(N'dbo.RatingScale', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[RatingScale] (
    [ScaleId] UNIQUEIDENTIFIER NOT NULL,
    [ScaleCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [ScaleType] NVARCHAR(100) NOT NULL,
    [MinScore] DECIMAL(9,4) NOT NULL,
    [MaxScore] DECIMAL(9,4) NOT NULL,
    [IsDefault] BIT NOT NULL,
    [EffectiveFrom] DATETIME2 NULL,
    [EffectiveTo] DATETIME2 NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_RatingScale] PRIMARY KEY ([ScaleId])
);
END;

IF OBJECT_ID(N'dbo.AchievementBand', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[AchievementBand] (
    [BandId] UNIQUEIDENTIFIER NOT NULL,
    [ScaleId] UNIQUEIDENTIFIER NOT NULL,
    [LowerBoundPct] DECIMAL(9,4) NULL,
    [UpperBoundPct] DECIMAL(9,4) NULL,
    [ScoreValue] DECIMAL(18,6) NOT NULL,
    [LabelEn] NVARCHAR(256) NULL,
    [LabelAm] NVARCHAR(256) NULL,
    [RagCode] NVARCHAR(100) NULL,
    [SortOrder] INT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_AchievementBand] PRIMARY KEY ([BandId])
);
END;

IF OBJECT_ID(N'dbo.ScoringPolicy', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ScoringPolicy] (
    [PolicyId] UNIQUEIDENTIFIER NOT NULL,
    [PolicyCode] NVARCHAR(100) NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [LevelStage] TINYINT NULL,
    [JobFamilyId] UNIQUEIDENTIFIER NULL,
    [ScaleId] UNIQUEIDENTIFIER NULL,
    [EarlyBonusPctPerDay] DECIMAL(9,4) NOT NULL,
    [EarlyBonusMaxPct] DECIMAL(9,4) NOT NULL,
    [LatePenaltyPctPerDay] DECIMAL(9,4) NOT NULL,
    [LatePenaltyMaxPct] DECIMAL(9,4) NOT NULL,
    [ZeroTargetMode] NVARCHAR(256) NOT NULL,
    [MinAchievementPct] DECIMAL(9,4) NULL,
    [MaxAchievementPct] DECIMAL(9,4) NULL,
    [ScoreFloor] DECIMAL(9,4) NULL,
    [QualitativePassScore] DECIMAL(9,4) NULL,
    [MilestoneMode] NVARCHAR(256) NULL,
    [SharedKpiMode] NVARCHAR(256) NULL,
    [VersionNo] INT NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    [EffectiveFrom] DATETIME2 NULL,
    [EffectiveTo] DATETIME2 NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_ScoringPolicy] PRIMARY KEY ([PolicyId])
);
END;

IF OBJECT_ID(N'dbo.ScoreMapping', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ScoreMapping] (
    [MappingId] UNIQUEIDENTIFIER NOT NULL,
    [PolicyId] UNIQUEIDENTIFIER NOT NULL,
    [KpiType] NVARCHAR(100) NULL,
    [AchievementFromPct] DECIMAL(9,4) NOT NULL,
    [AchievementToPct] DECIMAL(9,4) NULL,
    [ScoreValue] DECIMAL(18,6) NOT NULL,
    [MappingKind] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ScoreMapping] PRIMARY KEY ([MappingId])
);
END;

IF OBJECT_ID(N'dbo.ActualVerificationHistory', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ActualVerificationHistory] (
    [VerificationHistoryId] UNIQUEIDENTIFIER NOT NULL,
    [ActualId] UNIQUEIDENTIFIER NOT NULL,
    [StepCode] NVARCHAR(100) NOT NULL,
    [Action] NVARCHAR(256) NOT NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [Comments] NVARCHAR(MAX) NULL,
    [FromStatus] NVARCHAR(100) NULL,
    [ToStatus] NVARCHAR(100) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_ActualVerificationHistory] PRIMARY KEY ([VerificationHistoryId])
);
END;

IF OBJECT_ID(N'dbo.WorkflowStepDefinition', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[WorkflowStepDefinition] (
    [StepDefId] UNIQUEIDENTIFIER NOT NULL,
    [DefinitionId] UNIQUEIDENTIFIER NOT NULL,
    [StepCode] NVARCHAR(100) NOT NULL,
    [StepNameEn] NVARCHAR(256) NULL,
    [StepNameAm] NVARCHAR(256) NULL,
    [SequenceNo] INT NOT NULL,
    [ApproverRuleJson] NVARCHAR(MAX) NULL,
    [RequiredRole] NVARCHAR(256) NULL,
    [SlaHours] DECIMAL(9,4) NULL,
    [IsParallel] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_WorkflowStepDefinition] PRIMARY KEY ([StepDefId])
);
END;

IF OBJECT_ID(N'dbo.WorkflowTransition', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[WorkflowTransition] (
    [TransitionId] UNIQUEIDENTIFIER NOT NULL,
    [DefinitionId] UNIQUEIDENTIFIER NOT NULL,
    [FromStepCode] NVARCHAR(100) NULL,
    [ToStepCode] NVARCHAR(100) NOT NULL,
    [ActionCode] NVARCHAR(100) NOT NULL,
    [ConditionJson] NVARCHAR(MAX) NULL,
    [RequireComment] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_WorkflowTransition] PRIMARY KEY ([TransitionId])
);
END;

IF OBJECT_ID(N'dbo.ApprovalMatrix', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ApprovalMatrix] (
    [MatrixId] UNIQUEIDENTIFIER NOT NULL,
    [WorkflowType] NVARCHAR(100) NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [RoleName] NVARCHAR(256) NOT NULL,
    [LevelStageMin] TINYINT NULL,
    [LevelStageMax] TINYINT NULL,
    [UnitId] UNIQUEIDENTIFIER NULL,
    [ThresholdPct] DECIMAL(9,4) NULL,
    [ApproverUserId] NVARCHAR(256) NULL,
    [DelegateUserId] NVARCHAR(256) NULL,
    [PrioritySeq] INT NOT NULL,
    [EffectiveFrom] DATETIMEOFFSET NULL,
    [EffectiveTo] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ApprovalMatrix] PRIMARY KEY ([MatrixId])
);
END;

IF OBJECT_ID(N'dbo.EscalationRule', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[EscalationRule] (
    [EscalationRuleId] UNIQUEIDENTIFIER NOT NULL,
    [DefinitionId] UNIQUEIDENTIFIER NULL,
    [StepCode] NVARCHAR(100) NULL,
    [EscalateAfterHours] DECIMAL(9,4) NOT NULL,
    [EscalateToRole] NVARCHAR(256) NULL,
    [EscalateToUserId] NVARCHAR(256) NULL,
    [MaxEscalations] INT NOT NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_EscalationRule] PRIMARY KEY ([EscalationRuleId])
);
END;

IF OBJECT_ID(N'dbo.Permission', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Permission] (
    [PermissionId] UNIQUEIDENTIFIER NOT NULL,
    [PermissionCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NULL,
    [Module] NVARCHAR(256) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [DataClassification] NVARCHAR(256) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_Permission] PRIMARY KEY ([PermissionId])
);
END;

IF OBJECT_ID(N'dbo.RolePermission', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[RolePermission] (
    [RolePermissionId] UNIQUEIDENTIFIER NOT NULL,
    [RoleName] NVARCHAR(256) NOT NULL,
    [PermissionCode] NVARCHAR(100) NOT NULL,
    [ScopeType] NVARCHAR(100) NOT NULL,
    [ScopeValue] NVARCHAR(256) NOT NULL,
    [GrantedBy] NVARCHAR(256) NULL,
    [GrantedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_RolePermission] PRIMARY KEY ([RolePermissionId])
);
END;

IF OBJECT_ID(N'dbo.FieldAccessPolicy', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FieldAccessPolicy] (
    [PolicyId] UNIQUEIDENTIFIER NOT NULL,
    [EntityName] NVARCHAR(256) NOT NULL,
    [FieldName] NVARCHAR(256) NOT NULL,
    [RoleName] NVARCHAR(256) NOT NULL,
    [AccessLevel] NVARCHAR(100) NOT NULL,
    [DataClassification] NVARCHAR(256) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_FieldAccessPolicy] PRIMARY KEY ([PolicyId])
);
END;

IF OBJECT_ID(N'dbo.DataClassification', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[DataClassification] (
    [ClassificationId] UNIQUEIDENTIFIER NOT NULL,
    [ClassificationCode] NVARCHAR(100) NOT NULL,
    [DescriptionEn] NVARCHAR(MAX) NULL,
    [DescriptionAm] NVARCHAR(MAX) NULL,
    [HandlingRequirements] NVARCHAR(256) NULL,
    [RetentionDays] INT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_DataClassification] PRIMARY KEY ([ClassificationId])
);
END;

IF OBJECT_ID(N'dbo.PeriodCloseRun', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[PeriodCloseRun] (
    [RunId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [InitiatedBy] NVARCHAR(256) NULL,
    [StartedAtUtc] DATETIMEOFFSET NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [TotalSubjects] INT NOT NULL,
    [ProcessedCount] INT NOT NULL,
    [FailedCount] INT NOT NULL,
    [ErrorSummary] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_PeriodCloseRun] PRIMARY KEY ([RunId])
);
END;

IF OBJECT_ID(N'dbo.FinalizationBatch', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FinalizationBatch] (
    [BatchId] UNIQUEIDENTIFIER NOT NULL,
    [RunId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ItemCount] INT NOT NULL,
    [SucceededCount] INT NOT NULL,
    [FailedCount] INT NOT NULL,
    [StartedAtUtc] DATETIMEOFFSET NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_FinalizationBatch] PRIMARY KEY ([BatchId])
);
END;

IF OBJECT_ID(N'dbo.CompletenessGateResult', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompletenessGateResult] (
    [GateResultId] UNIQUEIDENTIFIER NOT NULL,
    [RunId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [GateCode] NVARCHAR(100) NOT NULL,
    [IsPassed] BIT NOT NULL,
    [DetailJson] NVARCHAR(MAX) NULL,
    [EvaluatedAtUtc] DATETIMEOFFSET NOT NULL,
    [WaivedBy] NVARCHAR(256) NULL,
    [WaivedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CompletenessGateResult] PRIMARY KEY ([GateResultId])
);
END;

IF OBJECT_ID(N'dbo.WaiveRequest', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[WaiveRequest] (
    [WaiveId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [GateResultId] UNIQUEIDENTIFIER NULL,
    [Reason] NVARCHAR(MAX) NOT NULL,
    [RequestedBy] NVARCHAR(256) NOT NULL,
    [RequestedAtUtc] DATETIMEOFFSET NOT NULL,
    [DecidedBy] NVARCHAR(256) NULL,
    [Decision] NVARCHAR(256) NULL,
    [DecidedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_WaiveRequest] PRIMARY KEY ([WaiveId])
);
END;

IF OBJECT_ID(N'dbo.NotificationTemplate', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[NotificationTemplate] (
    [TemplateId] UNIQUEIDENTIFIER NOT NULL,
    [TemplateCode] NVARCHAR(MAX) NOT NULL,
    [Channel] NVARCHAR(100) NOT NULL,
    [SubjectTemplate] NVARCHAR(MAX) NULL,
    [BodyTemplate] NVARCHAR(MAX) NULL,
    [Locale] NVARCHAR(100) NOT NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_NotificationTemplate] PRIMARY KEY ([TemplateId])
);
END;

IF OBJECT_ID(N'dbo.NotificationDispatch', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[NotificationDispatch] (
    [DispatchId] UNIQUEIDENTIFIER NOT NULL,
    [NotificationId] UNIQUEIDENTIFIER NULL,
    [OutboxId] UNIQUEIDENTIFIER NULL,
    [Channel] NVARCHAR(100) NOT NULL,
    [Recipient] NVARCHAR(256) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [AttemptCount] INT NOT NULL,
    [NextAttemptAtUtc] DATETIMEOFFSET NULL,
    [LastError] NVARCHAR(MAX) NULL,
    [SentAtUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_NotificationDispatch] PRIMARY KEY ([DispatchId])
);
END;

IF OBJECT_ID(N'dbo.UnitPerformanceSummary', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[UnitPerformanceSummary] (
    [SummaryId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PerspectiveId] UNIQUEIDENTIFIER NOT NULL,
    [AvgAchievementPct] DECIMAL(9,4) NULL,
    [AvgFinalScore] DECIMAL(9,4) NULL,
    [KpiLineCount] INT NOT NULL,
    [EmployeeCount] INT NOT NULL,
    [RefreshedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_UnitPerformanceSummary] PRIMARY KEY ([SummaryId])
);
END;

IF OBJECT_ID(N'dbo.CalendarDimension', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CalendarDimension] (
    [DateKey] INT NOT NULL,
    [GregorianDate] DATETIME2 NOT NULL,
    [DayOfWeekName] NVARCHAR(256) NULL,
    [IsWeekend] BIT NOT NULL,
    [FiscalPeriodId] UNIQUEIDENTIFIER NULL,
    [EthiopianHolidayNameEn] NVARCHAR(256) NULL,
    [EthiopianHolidayNameAm] NVARCHAR(256) NULL,
    CONSTRAINT [PK_CalendarDimension] PRIMARY KEY ([DateKey])
);
END;

IF OBJECT_ID(N'dbo.RetentionPolicy', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[RetentionPolicy] (
    [RetentionPolicyId] UNIQUEIDENTIFIER NOT NULL,
    [EntityName] NVARCHAR(256) NOT NULL,
    [RetentionDays] INT NOT NULL,
    [ArchiveAfterDays] INT NULL,
    [ActionOnExpiry] NVARCHAR(256) NOT NULL,
    [LegalHoldExempt] BIT NOT NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_RetentionPolicy] PRIMARY KEY ([RetentionPolicyId])
);
END;

IF OBJECT_ID(N'dbo.DataSubjectRequest', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[DataSubjectRequest] (
    [DsrId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectEmployeeId] UNIQUEIDENTIFIER NULL,
    [RequestType] NVARCHAR(100) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RequestedBy] NVARCHAR(256) NOT NULL,
    [RequestedAtUtc] DATETIMEOFFSET NOT NULL,
    [DecidedBy] NVARCHAR(256) NULL,
    [DecidedAtUtc] DATETIMEOFFSET NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [Notes] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_DataSubjectRequest] PRIMARY KEY ([DsrId])
);
END;

IF OBJECT_ID(N'dbo.PersonalDataAccessLog', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[PersonalDataAccessLog] (
    [AccessLogId] UNIQUEIDENTIFIER NOT NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [SubjectEmployeeId] UNIQUEIDENTIFIER NULL,
    [EntityType] NVARCHAR(100) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NULL,
    [AccessType] NVARCHAR(100) NOT NULL,
    [Purpose] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_PersonalDataAccessLog] PRIMARY KEY ([AccessLogId])
);
END;

IF OBJECT_ID(N'dbo.SecurityKeyReference', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SecurityKeyReference] (
    [KeyRefId] UNIQUEIDENTIFIER NOT NULL,
    [KeyAlias] NVARCHAR(256) NOT NULL,
    [KeyProvider] NVARCHAR(256) NULL,
    [VersionNo] INT NOT NULL,
    [RotatedAtUtc] DATETIMEOFFSET NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_SecurityKeyReference] PRIMARY KEY ([KeyRefId])
);
END;

IF OBJECT_ID(N'dbo.ObjectiveLibrary', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ObjectiveLibrary] (
    [LibraryId] UNIQUEIDENTIFIER NOT NULL,
    [ObjectiveCode] NVARCHAR(100) NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [TitleAm] NVARCHAR(256) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [PerspectiveCode] NVARCHAR(100) NULL,
    [DefaultWeightPct] DECIMAL(9,4) NULL,
    [TagsJson] NVARCHAR(MAX) NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ObjectiveLibrary] PRIMARY KEY ([LibraryId])
);
END;

IF OBJECT_ID(N'dbo.CompetencyKpiLink', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompetencyKpiLink] (
    [LinkId] UNIQUEIDENTIFIER NOT NULL,
    [CompetencyItemId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [ContributionPct] DECIMAL(9,4) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CompetencyKpiLink] PRIMARY KEY ([LinkId])
);
END;

IF OBJECT_ID(N'dbo.KpiContribution', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KpiContribution] (
    [ContributionId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [ContributionPct] DECIMAL(9,4) NOT NULL,
    [SourceActualId] UNIQUEIDENTIFIER NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_KpiContribution] PRIMARY KEY ([ContributionId])
);
END;

IF OBJECT_ID(N'dbo.BudgetLine', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[BudgetLine] (
    [BudgetLineId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [BudgetAmount] DECIMAL(18,4) NOT NULL,
    [ActualAmount] DECIMAL(18,4) NULL,
    [CurrencyCode] NVARCHAR(100) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_BudgetLine] PRIMARY KEY ([BudgetLineId])
);
END;

IF OBJECT_ID(N'dbo.SyncConflict', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SyncConflict] (
    [ConflictId] UNIQUEIDENTIFIER NOT NULL,
    [EntityType] NVARCHAR(100) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NOT NULL,
    [ClientValueJson] NVARCHAR(MAX) NULL,
    [ServerValueJson] NVARCHAR(MAX) NULL,
    [ResolutionStatus] NVARCHAR(100) NOT NULL,
    [ResolvedBy] NVARCHAR(256) NULL,
    [ResolvedAtUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_SyncConflict] PRIMARY KEY ([ConflictId])
);
END;

IF OBJECT_ID(N'dbo.FeatureFlag', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FeatureFlag] (
    [FlagId] UNIQUEIDENTIFIER NOT NULL,
    [FlagCode] NVARCHAR(100) NOT NULL,
    [Description] NVARCHAR(MAX) NULL,
    [IsEnabled] BIT NOT NULL,
    [RolloutPct] DECIMAL(9,4) NOT NULL,
    [TargetRolesJson] NVARCHAR(MAX) NULL,
    [UpdatedBy] NVARCHAR(256) NULL,
    [UpdatedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_FeatureFlag] PRIMARY KEY ([FlagId])
);
END;

IF OBJECT_ID(N'dbo.IntegrationReconciliation', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[IntegrationReconciliation] (
    [ReconciliationId] UNIQUEIDENTIFIER NOT NULL,
    [RegistryId] UNIQUEIDENTIFIER NULL,
    [RunAtUtc] DATETIMEOFFSET NOT NULL,
    [MatchedCount] INT NOT NULL,
    [MismatchedCount] INT NOT NULL,
    [DetailJson] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_IntegrationReconciliation] PRIMARY KEY ([ReconciliationId])
);
END;

