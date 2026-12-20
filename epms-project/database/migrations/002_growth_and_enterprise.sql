-- 002: Growth & Enterprise Portfolio Tables (idempotent, GO-free)

IF OBJECT_ID(N'dbo.CompensationBand', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompensationBand] (
    [BandId] UNIQUEIDENTIFIER NOT NULL,
    [GradeCode] NVARCHAR(100) NOT NULL,
    [MinSalary] DECIMAL(18,4) NOT NULL,
    [MidSalary] DECIMAL(18,4) NOT NULL,
    [MaxSalary] DECIMAL(18,4) NOT NULL,
    [Currency] NVARCHAR(100) NOT NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CompensationBand] PRIMARY KEY ([BandId])
);
END;

IF OBJECT_ID(N'dbo.CompensationReview', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompensationReview] (
    [CompensationId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SnapshotId] UNIQUEIDENTIFIER NULL,
    [FinalScore] DECIMAL(9,4) NOT NULL,
    [Rating] INT NOT NULL,
    [MeritPct] DECIMAL(9,4) NOT NULL,
    [BonusPctOfSalary] DECIMAL(18,4) NOT NULL,
    [CurrentSalary] DECIMAL(18,4) NULL,
    [RecommendedSalary] DECIMAL(18,4) NULL,
    [BonusAmount] DECIMAL(18,4) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CalculatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CompensationReview] PRIMARY KEY ([CompensationId])
);
END;

IF OBJECT_ID(N'dbo.FeedbackEntry', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FeedbackEntry] (
    [FeedbackId] UNIQUEIDENTIFIER NOT NULL,
    [FromEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [ToEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [FeedbackType] NVARCHAR(100) NOT NULL,
    [Body] NVARCHAR(MAX) NOT NULL,
    [IsAnonymous] BIT NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_FeedbackEntry] PRIMARY KEY ([FeedbackId])
);
END;

IF OBJECT_ID(N'dbo.CheckIn', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CheckIn] (
    [CheckInId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [Accomplishments] NVARCHAR(256) NOT NULL,
    [Blockers] NVARCHAR(256) NOT NULL,
    [PrioritiesNext] NVARCHAR(256) NOT NULL,
    [EnergyScore] INT NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_CheckIn] PRIMARY KEY ([CheckInId])
);
END;

IF OBJECT_ID(N'dbo.EngagementSurvey', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[EngagementSurvey] (
    [SurveyId] UNIQUEIDENTIFIER NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [Description] NVARCHAR(MAX) NULL,
    [IsAnonymous] BIT NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_EngagementSurvey] PRIMARY KEY ([SurveyId])
);
END;

IF OBJECT_ID(N'dbo.SurveyQuestion', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SurveyQuestion] (
    [QuestionId] UNIQUEIDENTIFIER NOT NULL,
    [SurveyId] UNIQUEIDENTIFIER NOT NULL,
    [TextEn] NVARCHAR(MAX) NOT NULL,
    [TextAm] NVARCHAR(MAX) NULL,
    [QuestionType] NVARCHAR(100) NOT NULL,
    [DisplayOrder] INT NOT NULL,
    CONSTRAINT [PK_SurveyQuestion] PRIMARY KEY ([QuestionId])
);
END;

IF OBJECT_ID(N'dbo.SurveyResponse', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SurveyResponse] (
    [ResponseId] UNIQUEIDENTIFIER NOT NULL,
    [SurveyId] UNIQUEIDENTIFIER NOT NULL,
    [QuestionId] UNIQUEIDENTIFIER NOT NULL,
    [RespondentHash] NVARCHAR(256) NULL,
    [RatingValue] DECIMAL(18,6) NULL,
    [TextAnswer] NVARCHAR(MAX) NULL,
    [SubmittedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_SurveyResponse] PRIMARY KEY ([ResponseId])
);
END;

IF OBJECT_ID(N'dbo.RecognitionAward', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[RecognitionAward] (
    [AwardId] UNIQUEIDENTIFIER NOT NULL,
    [FromEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [ToEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [Reason] NVARCHAR(MAX) NOT NULL,
    [Points] INT NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_RecognitionAward] PRIMARY KEY ([AwardId])
);
END;

IF OBJECT_ID(N'dbo.Okr', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Okr] (
    [OkrId] UNIQUEIDENTIFIER NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [OwnerUnitId] UNIQUEIDENTIFIER NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NULL,
    [CycleLabel] NVARCHAR(256) NOT NULL,
    [ConfidencePct] DECIMAL(9,4) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_Okr] PRIMARY KEY ([OkrId])
);
END;

IF OBJECT_ID(N'dbo.KeyResult', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KeyResult] (
    [KeyResultId] UNIQUEIDENTIFIER NOT NULL,
    [OkrId] UNIQUEIDENTIFIER NOT NULL,
    [LinkedKpiId] UNIQUEIDENTIFIER NULL,
    [WeightPct] DECIMAL(9,4) NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [StartValue] DECIMAL(18,6) NOT NULL,
    [CurrentValue] DECIMAL(18,6) NOT NULL,
    [TargetValue] DECIMAL(18,6) NOT NULL,
    [ProgressPct] DECIMAL(9,4) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_KeyResult] PRIMARY KEY ([KeyResultId])
);
END;

IF OBJECT_ID(N'dbo.OkrCheckIn', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[OkrCheckIn] (
    [CheckInId] UNIQUEIDENTIFIER NOT NULL,
    [OkrId] UNIQUEIDENTIFIER NOT NULL,
    [ConfidencePct] DECIMAL(9,4) NOT NULL,
    [Note] NVARCHAR(MAX) NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_OkrCheckIn] PRIMARY KEY ([CheckInId])
);
END;

IF OBJECT_ID(N'dbo.TalentReview', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[TalentReview] (
    [TalentReviewId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [PerformanceScore] DECIMAL(9,4) NOT NULL,
    [PotentialScore] DECIMAL(9,4) NOT NULL,
    [NineBox] INT NOT NULL,
    [NineBoxLabel] NVARCHAR(256) NOT NULL,
    [RiskOfLoss] NVARCHAR(256) NULL,
    [Notes] NVARCHAR(MAX) NULL,
    [ReviewedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_TalentReview] PRIMARY KEY ([TalentReviewId])
);
END;

IF OBJECT_ID(N'dbo.SuccessionPlan', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SuccessionPlan] (
    [SuccessionId] UNIQUEIDENTIFIER NOT NULL,
    [PositionId] UNIQUEIDENTIFIER NULL,
    [UnitId] UNIQUEIDENTIFIER NULL,
    [IncumbentEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [SuccessorEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [Readiness] NVARCHAR(256) NOT NULL,
    [Criticality] NVARCHAR(256) NOT NULL,
    [DevelopmentNotes] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_SuccessionPlan] PRIMARY KEY ([SuccessionId])
);
END;

IF OBJECT_ID(N'dbo.ProbationReview', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ProbationReview] (
    [ProbationReviewId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [ReviewStage] NVARCHAR(256) NOT NULL,
    [DueDateUtc] DATETIMEOFFSET NOT NULL,
    [Score] DECIMAL(9,4) NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [Outcome] NVARCHAR(256) NULL,
    [ManagerComment] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ProbationReview] PRIMARY KEY ([ProbationReviewId])
);
END;

IF OBJECT_ID(N'dbo.FormTemplate', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FormTemplate] (
    [FormTemplateId] UNIQUEIDENTIFIER NOT NULL,
    [Name] NVARCHAR(256) NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [DefinitionJson] NVARCHAR(MAX) NOT NULL,
    [VersionNo] INT NOT NULL,
    [IsActive] BIT NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_FormTemplate] PRIMARY KEY ([FormTemplateId])
);
END;

IF OBJECT_ID(N'dbo.AiDraft', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[AiDraft] (
    [DraftId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [DraftType] NVARCHAR(100) NOT NULL,
    [GeneratedText] NVARCHAR(MAX) NOT NULL,
    [SourceContextJson] NVARCHAR(MAX) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ModelProvider] NVARCHAR(256) NULL,
    [PromptVersion] NVARCHAR(256) NULL,
    [SourceContextRedacted] BIT NOT NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    [RejectedReason] NVARCHAR(MAX) NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_AiDraft] PRIMARY KEY ([DraftId])
);
END;

IF OBJECT_ID(N'dbo.AttritionPrediction', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[AttritionPrediction] (
    [PredictionId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [RiskScore] INT NOT NULL,
    [RiskBand] NVARCHAR(100) NOT NULL,
    [RiskFactorsJson] NVARCHAR(MAX) NOT NULL,
    [PredictedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_AttritionPrediction] PRIMARY KEY ([PredictionId])
);
END;

IF OBJECT_ID(N'dbo.DsarRequest', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[DsarRequest] (
    [DsarId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [RequestType] NVARCHAR(100) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RequestedBy] NVARCHAR(256) NULL,
    [PayloadJson] NVARCHAR(MAX) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_DsarRequest] PRIMARY KEY ([DsarId])
);
END;

IF OBJECT_ID(N'dbo.ReportDefinition', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ReportDefinition] (
    [ReportDefinitionId] UNIQUEIDENTIFIER NOT NULL,
    [Name] NVARCHAR(256) NOT NULL,
    [EntityName] NVARCHAR(256) NOT NULL,
    [ColumnsJson] NVARCHAR(MAX) NOT NULL,
    [FiltersJson] NVARCHAR(MAX) NULL,
    [OwnerUserId] NVARCHAR(256) NULL,
    [IsShared] BIT NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_ReportDefinition] PRIMARY KEY ([ReportDefinitionId])
);
END;

IF OBJECT_ID(N'dbo.StrategicTheme', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[StrategicTheme] (
    [ThemeId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [ThemeCode] NVARCHAR(256) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [DisplayOrder] INT NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_StrategicTheme] PRIMARY KEY ([ThemeId])
);
END;

IF OBJECT_ID(N'dbo.StrategicInitiative', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[StrategicInitiative] (
    [InitiativeId] UNIQUEIDENTIFIER NOT NULL,
    [ThemeId] UNIQUEIDENTIFIER NULL,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [InitiativeCode] NVARCHAR(256) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [OwnerUnitId] UNIQUEIDENTIFIER NOT NULL,
    [SponsorEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [Priority] NVARCHAR(100) NOT NULL,
    [HealthStatus] NVARCHAR(100) NOT NULL,
    [StartDateUtc] DATETIMEOFFSET NULL,
    [EndDateUtc] DATETIMEOFFSET NULL,
    [BudgetAmount] DECIMAL(18,4) NOT NULL,
    [ActualCostAmount] DECIMAL(18,4) NOT NULL,
    [ExpectedBenefitAmount] DECIMAL(18,4) NULL,
    [BenefitRealizedAmount] DECIMAL(18,4) NOT NULL,
    [RiskLevel] NVARCHAR(100) NULL,
    [ProgressPct] DECIMAL(9,4) NOT NULL,
    [CurrencyCode] NVARCHAR(100) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_StrategicInitiative] PRIMARY KEY ([InitiativeId])
);
END;

IF OBJECT_ID(N'dbo.InitiativeMilestone', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[InitiativeMilestone] (
    [MilestoneId] UNIQUEIDENTIFIER NOT NULL,
    [InitiativeId] UNIQUEIDENTIFIER NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [TitleAm] NVARCHAR(256) NULL,
    [DueDateUtc] DATETIMEOFFSET NOT NULL,
    [CompletionPct] DECIMAL(9,4) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [EvidenceDocumentId] UNIQUEIDENTIFIER NULL,
    [Note] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_InitiativeMilestone] PRIMARY KEY ([MilestoneId])
);
END;

IF OBJECT_ID(N'dbo.InitiativeObjectiveLink', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[InitiativeObjectiveLink] (
    [LinkId] UNIQUEIDENTIFIER NOT NULL,
    [InitiativeId] UNIQUEIDENTIFIER NOT NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [ContributionPct] DECIMAL(9,4) NOT NULL,
    [LinkType] NVARCHAR(100) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_InitiativeObjectiveLink] PRIMARY KEY ([LinkId])
);
END;

IF OBJECT_ID(N'dbo.ActionPlan', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ActionPlan] (
    [ActionPlanId] UNIQUEIDENTIFIER NOT NULL,
    [InitiativeId] UNIQUEIDENTIFIER NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [Description] NVARCHAR(MAX) NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NULL,
    [StartDateUtc] DATETIMEOFFSET NULL,
    [EndDateUtc] DATETIMEOFFSET NULL,
    [BudgetAmount] DECIMAL(18,4) NOT NULL,
    [ActualCostAmount] DECIMAL(18,4) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ProgressPct] DECIMAL(9,4) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ActionPlan] PRIMARY KEY ([ActionPlanId])
);
END;

IF OBJECT_ID(N'dbo.ActionPlanItem', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ActionPlanItem] (
    [ItemId] UNIQUEIDENTIFIER NOT NULL,
    [ActionPlanId] UNIQUEIDENTIFIER NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [AssignedToEmployeeId] UNIQUEIDENTIFIER NULL,
    [DueDateUtc] DATETIMEOFFSET NULL,
    [CompletionPct] DECIMAL(9,4) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [Note] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ActionPlanItem] PRIMARY KEY ([ItemId])
);
END;

IF OBJECT_ID(N'dbo.StrategicRisk', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[StrategicRisk] (
    [RiskId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [ThemeId] UNIQUEIDENTIFIER NULL,
    [InitiativeId] UNIQUEIDENTIFIER NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NULL,
    [OwnerUnitId] UNIQUEIDENTIFIER NULL,
    [RiskCode] NVARCHAR(100) NOT NULL,
    [Category] NVARCHAR(256) NOT NULL,
    [DescriptionEn] NVARCHAR(MAX) NOT NULL,
    [Likelihood] INT NOT NULL,
    [Impact] INT NOT NULL,
    [ExposureScore] INT NOT NULL,
    [MitigationPlan] NVARCHAR(MAX) NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ReviewDateUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_StrategicRisk] PRIMARY KEY ([RiskId])
);
END;

IF OBJECT_ID(N'dbo.StrategicAssumption', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[StrategicAssumption] (
    [AssumptionId] UNIQUEIDENTIFIER NOT NULL,
    [ThemeId] UNIQUEIDENTIFIER NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NULL,
    [StatementEn] NVARCHAR(MAX) NOT NULL,
    [Basis] NVARCHAR(256) NULL,
    [ValidationStatus] NVARCHAR(100) NOT NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [ReviewDateUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_StrategicAssumption] PRIMARY KEY ([AssumptionId])
);
END;

IF OBJECT_ID(N'dbo.CauseEffectHypothesis', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CauseEffectHypothesis] (
    [HypothesisId] UNIQUEIDENTIFIER NOT NULL,
    [ParentObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [ChildObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [StatementEn] NVARCHAR(MAX) NOT NULL,
    [AssumptionText] NVARCHAR(MAX) NULL,
    [ConfidencePct] DECIMAL(9,4) NOT NULL,
    [EvidenceStatus] NVARCHAR(100) NOT NULL,
    [ReviewDateUtc] DATETIMEOFFSET NULL,
    [CreatedByEmployeeId] UNIQUEIDENTIFIER NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CauseEffectHypothesis] PRIMARY KEY ([HypothesisId])
);
END;

IF OBJECT_ID(N'dbo.MetricDefinition', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[MetricDefinition] (
    [MetricDefinitionId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [BusinessDefinitionEn] NVARCHAR(256) NOT NULL,
    [BusinessDefinitionAm] NVARCHAR(256) NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [StewardEmployeeId] UNIQUEIDENTIFIER NULL,
    [SourceSystem] NVARCHAR(256) NULL,
    [SourceField] NVARCHAR(256) NULL,
    [RefreshCadence] NVARCHAR(256) NOT NULL,
    [RefreshSlaHours] INT NOT NULL,
    [Classification] NVARCHAR(256) NOT NULL,
    [QualityRulesJson] NVARCHAR(MAX) NULL,
    [LineageJson] NVARCHAR(MAX) NULL,
    [UnitConversionJson] NVARCHAR(MAX) NULL,
    [IsCertified] BIT NOT NULL,
    [CertifiedBy] NVARCHAR(256) NULL,
    [CertifiedAtUtc] DATETIMEOFFSET NULL,
    [ReviewDateUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_MetricDefinition] PRIMARY KEY ([MetricDefinitionId])
);
END;

IF OBJECT_ID(N'dbo.KpiTargetScenario', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KpiTargetScenario] (
    [ScenarioId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [ScenarioType] NVARCHAR(100) NOT NULL,
    [TargetValue] DECIMAL(18,6) NOT NULL,
    [ConfidencePct] DECIMAL(9,4) NULL,
    [Assumption] NVARCHAR(256) NULL,
    [IsApproved] BIT NOT NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    [CreatedBy] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_KpiTargetScenario] PRIMARY KEY ([ScenarioId])
);
END;

IF OBJECT_ID(N'dbo.KpiForecast', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KpiForecast] (
    [ForecastId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [ForecastValue] DECIMAL(18,6) NOT NULL,
    [ConfidencePct] DECIMAL(9,4) NULL,
    [Method] NVARCHAR(256) NOT NULL,
    [BacktestErrorPct] DECIMAL(9,4) NULL,
    [DetailJson] NVARCHAR(MAX) NULL,
    [CreatedBy] NVARCHAR(256) NOT NULL,
    [GeneratedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_KpiForecast] PRIMARY KEY ([ForecastId])
);
END;

IF OBJECT_ID(N'dbo.DataQualityResult', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[DataQualityResult] (
    [ResultId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [RuleName] NVARCHAR(256) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [Detail] NVARCHAR(MAX) NULL,
    [ActualId] UNIQUEIDENTIFIER NULL,
    [CheckedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_DataQualityResult] PRIMARY KEY ([ResultId])
);
END;

IF OBJECT_ID(N'dbo.ReportExportJob', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ReportExportJob] (
    [ExportId] UNIQUEIDENTIFIER NOT NULL,
    [ReportCode] NVARCHAR(100) NOT NULL,
    [Format] NVARCHAR(256) NOT NULL,
    [ParametersJson] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(256) NOT NULL,
    [ArtifactBlobUri] NVARCHAR(MAX) NULL,
    [ContentType] NVARCHAR(100) NULL,
    [ArtifactSizeBytes] BIGINT NOT NULL,
    [Error] NVARCHAR(MAX) NULL,
    [RequestedBy] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [ExpiresAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_ReportExportJob] PRIMARY KEY ([ExportId])
);
END;

IF OBJECT_ID(N'dbo.ReportSubscription', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ReportSubscription] (
    [SubscriptionId] UNIQUEIDENTIFIER NOT NULL,
    [ReportCode] NVARCHAR(100) NOT NULL,
    [Format] NVARCHAR(256) NOT NULL,
    [ParametersJson] NVARCHAR(MAX) NULL,
    [ScheduleCron] NVARCHAR(256) NOT NULL,
    [RecipientsJson] NVARCHAR(MAX) NOT NULL,
    [IsActive] BIT NOT NULL,
    [LastExportId] UNIQUEIDENTIFIER NULL,
    [LastRunAtUtc] DATETIMEOFFSET NULL,
    [NextRunAtUtc] DATETIMEOFFSET NULL,
    [OwnerUserId] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ReportSubscription] PRIMARY KEY ([SubscriptionId])
);
END;

IF OBJECT_ID(N'dbo.CollaborationComment', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CollaborationComment] (
    [CommentId] UNIQUEIDENTIFIER NOT NULL,
    [EntityType] NVARCHAR(256) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NOT NULL,
    [ParentCommentId] UNIQUEIDENTIFIER NULL,
    [AuthorUserId] NVARCHAR(256) NOT NULL,
    [Body] NVARCHAR(MAX) NOT NULL,
    [MentionUserIdsJson] NVARCHAR(MAX) NULL,
    [IsResolved] BIT NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CollaborationComment] PRIMARY KEY ([CommentId])
);
END;

IF OBJECT_ID(N'dbo.WorkflowDefinition', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[WorkflowDefinition] (
    [DefinitionId] UNIQUEIDENTIFIER NOT NULL,
    [Code] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [VersionNo] INT NOT NULL,
    [IsActive] BIT NOT NULL,
    [DefinitionJson] NVARCHAR(MAX) NOT NULL,
    [EffectiveFromUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_WorkflowDefinition] PRIMARY KEY ([DefinitionId])
);
END;

IF OBJECT_ID(N'dbo.FormSubmission', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FormSubmission] (
    [SubmissionId] UNIQUEIDENTIFIER NOT NULL,
    [FormTemplateId] UNIQUEIDENTIFIER NOT NULL,
    [EntityType] NVARCHAR(100) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NOT NULL,
    [SubmittedByUserId] NVARCHAR(256) NOT NULL,
    [ValuesJson] NVARCHAR(MAX) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ValidationErrorsJson] NVARCHAR(MAX) NULL,
    [SubmittedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_FormSubmission] PRIMARY KEY ([SubmissionId])
);
END;

IF OBJECT_ID(N'dbo.IndividualDevelopmentPlan', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[IndividualDevelopmentPlan] (
    [PlanId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ProgressPct] DECIMAL(9,4) NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_IndividualDevelopmentPlan] PRIMARY KEY ([PlanId])
);
END;

IF OBJECT_ID(N'dbo.DevelopmentGoal', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[DevelopmentGoal] (
    [GoalId] UNIQUEIDENTIFIER NOT NULL,
    [PlanId] UNIQUEIDENTIFIER NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [CompetencyItemId] UNIQUEIDENTIFIER NULL,
    [GoalType] NVARCHAR(100) NOT NULL,
    [TargetValue] DECIMAL(18,6) NOT NULL,
    [CurrentValue] DECIMAL(18,6) NOT NULL,
    [ProgressPct] DECIMAL(9,4) NOT NULL,
    [DueDateUtc] DATETIMEOFFSET NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_DevelopmentGoal] PRIMARY KEY ([GoalId])
);
END;

IF OBJECT_ID(N'dbo.LearningAssignment', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[LearningAssignment] (
    [AssignmentId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [DevelopmentGoalId] UNIQUEIDENTIFIER NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [Provider] NVARCHAR(256) NOT NULL,
    [ExternalCourseId] NVARCHAR(256) NULL,
    [DueDateUtc] DATETIMEOFFSET NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [CompletionPct] DECIMAL(9,4) NOT NULL,
    [ScorePct] DECIMAL(9,4) NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_LearningAssignment] PRIMARY KEY ([AssignmentId])
);
END;

IF OBJECT_ID(N'dbo.CertificationRecord', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CertificationRecord] (
    [CertificationId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [Issuer] NVARCHAR(256) NOT NULL,
    [IssuedAtUtc] DATETIMEOFFSET NOT NULL,
    [ExpiresAtUtc] DATETIMEOFFSET NULL,
    [CredentialRef] NVARCHAR(256) NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CertificationRecord] PRIMARY KEY ([CertificationId])
);
END;

IF OBJECT_ID(N'dbo.SurveyInvitation', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SurveyInvitation] (
    [InvitationId] UNIQUEIDENTIFIER NOT NULL,
    [SurveyId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [ResponseTokenHash] NVARCHAR(256) NOT NULL,
    [SentAtUtc] DATETIMEOFFSET NOT NULL,
    [ReminderCount] INT NOT NULL,
    [RespondedAtUtc] DATETIMEOFFSET NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_SurveyInvitation] PRIMARY KEY ([InvitationId])
);
END;

IF OBJECT_ID(N'dbo.CompensationCycle', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompensationCycle] (
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [BudgetAmount] DECIMAL(18,4) NOT NULL,
    [CurrencyCode] NVARCHAR(100) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CompensationCycle] PRIMARY KEY ([CycleId])
);
END;

IF OBJECT_ID(N'dbo.PayEquityFinding', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[PayEquityFinding] (
    [FindingId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [GradeCode] NVARCHAR(100) NOT NULL,
    [Salary] DECIMAL(18,4) NOT NULL,
    [GradeMedianSalary] DECIMAL(18,4) NOT NULL,
    [GapPct] DECIMAL(9,4) NOT NULL,
    [RiskBand] NVARCHAR(100) NOT NULL,
    [AnalyzedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_PayEquityFinding] PRIMARY KEY ([FindingId])
);
END;

IF OBJECT_ID(N'dbo.NotificationPreference', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[NotificationPreference] (
    [PreferenceId] UNIQUEIDENTIFIER NOT NULL,
    [UserId] NVARCHAR(256) NOT NULL,
    [Category] NVARCHAR(256) NOT NULL,
    [InAppEnabled] BIT NOT NULL,
    [EmailEnabled] BIT NOT NULL,
    [SmsEnabled] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_NotificationPreference] PRIMARY KEY ([PreferenceId])
);
END;

IF OBJECT_ID(N'dbo.SavedView', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SavedView] (
    [ViewId] UNIQUEIDENTIFIER NOT NULL,
    [UserId] NVARCHAR(256) NOT NULL,
    [PageKey] NVARCHAR(256) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [StateJson] NVARCHAR(MAX) NOT NULL,
    [IsDefault] BIT NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_SavedView] PRIMARY KEY ([ViewId])
);
END;

IF OBJECT_ID(N'dbo.DashboardWidgetConfig', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[DashboardWidgetConfig] (
    [ConfigId] UNIQUEIDENTIFIER NOT NULL,
    [UserId] NVARCHAR(256) NOT NULL,
    [WidgetCode] NVARCHAR(100) NOT NULL,
    [SettingsJson] NVARCHAR(MAX) NULL,
    [DisplayOrder] INT NOT NULL,
    [IsVisible] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_DashboardWidgetConfig] PRIMARY KEY ([ConfigId])
);
END;

IF OBJECT_ID(N'dbo.LegalEntity', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[LegalEntity] (
    [LegalEntityId] UNIQUEIDENTIFIER NOT NULL,
    [EntityCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [CountryCode] NVARCHAR(100) NULL,
    [BaseCurrencyCode] NVARCHAR(100) NOT NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_LegalEntity] PRIMARY KEY ([LegalEntityId])
);
END;

IF OBJECT_ID(N'dbo.CostCenter', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CostCenter] (
    [CostCenterId] UNIQUEIDENTIFIER NOT NULL,
    [CostCenterCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CostCenter] PRIMARY KEY ([CostCenterId])
);
END;

IF OBJECT_ID(N'dbo.ExchangeRate', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ExchangeRate] (
    [RateId] UNIQUEIDENTIFIER NOT NULL,
    [FromCurrency] NVARCHAR(100) NOT NULL,
    [ToCurrency] NVARCHAR(100) NOT NULL,
    [RateDate] DATETIME2 NOT NULL,
    [Rate] DECIMAL(18,4) NOT NULL,
    [Source] NVARCHAR(256) NULL,
    CONSTRAINT [PK_ExchangeRate] PRIMARY KEY ([RateId])
);
END;

IF OBJECT_ID(N'dbo.JobRunLog', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[JobRunLog] (
    [RunId] UNIQUEIDENTIFIER NOT NULL,
    [JobCode] NVARCHAR(100) NOT NULL,
    [BatchId] UNIQUEIDENTIFIER NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [Detail] NVARCHAR(MAX) NULL,
    [StartedAtUtc] DATETIMEOFFSET NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_JobRunLog] PRIMARY KEY ([RunId])
);
END;

