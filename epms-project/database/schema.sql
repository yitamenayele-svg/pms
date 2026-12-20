-- =============================================================================
-- EPMS / Strategic Balanced Scorecard — Master SQL Server Schema
-- Covers ASP.NET Identity, all 137 EPMS domain tables, indexes, constraints,
-- analytical views, and stored procedures.
-- =============================================================================

-- ASP.NET Core Identity Tables
IF OBJECT_ID(N'dbo.AspNetRoles', N'U') IS NULL
CREATE TABLE [dbo].[AspNetRoles] (
    [Id] NVARCHAR(450) NOT NULL PRIMARY KEY,
    [Name] NVARCHAR(256) NULL,
    [NormalizedName] NVARCHAR(256) NULL,
    [ConcurrencyStamp] NVARCHAR(MAX) NULL
);
IF OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL
CREATE TABLE [dbo].[AspNetUsers] (
    [Id] NVARCHAR(450) NOT NULL PRIMARY KEY,
    [UserName] NVARCHAR(256) NULL,
    [NormalizedUserName] NVARCHAR(256) NULL,
    [Email] NVARCHAR(256) NULL,
    [NormalizedEmail] NVARCHAR(256) NULL,
    [EmailConfirmed] BIT NOT NULL,
    [PasswordHash] NVARCHAR(MAX) NULL,
    [SecurityStamp] NVARCHAR(MAX) NULL,
    [ConcurrencyStamp] NVARCHAR(MAX) NULL,
    [PhoneNumber] NVARCHAR(MAX) NULL,
    [PhoneNumberConfirmed] BIT NOT NULL,
    [TwoFactorEnabled] BIT NOT NULL,
    [LockoutEnd] DATETIMEOFFSET NULL,
    [LockoutEnabled] BIT NOT NULL,
    [AccessFailedCount] INT NOT NULL
);
IF OBJECT_ID(N'dbo.AspNetRoleClaims', N'U') IS NULL
CREATE TABLE [dbo].[AspNetRoleClaims] (
    [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    [RoleId] NVARCHAR(450) NOT NULL REFERENCES [dbo].[AspNetRoles]([Id]) ON DELETE CASCADE,
    [ClaimType] NVARCHAR(MAX) NULL,
    [ClaimValue] NVARCHAR(MAX) NULL
);
IF OBJECT_ID(N'dbo.AspNetUserClaims', N'U') IS NULL
CREATE TABLE [dbo].[AspNetUserClaims] (
    [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    [UserId] NVARCHAR(450) NOT NULL REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE CASCADE,
    [ClaimType] NVARCHAR(MAX) NULL,
    [ClaimValue] NVARCHAR(MAX) NULL
);
IF OBJECT_ID(N'dbo.AspNetUserLogins', N'U') IS NULL
CREATE TABLE [dbo].[AspNetUserLogins] (
    [LoginProvider] NVARCHAR(450) NOT NULL,
    [ProviderKey] NVARCHAR(450) NOT NULL,
    [ProviderDisplayName] NVARCHAR(MAX) NULL,
    [UserId] NVARCHAR(450) NOT NULL REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE CASCADE,
    PRIMARY KEY ([LoginProvider], [ProviderKey])
);
IF OBJECT_ID(N'dbo.AspNetUserRoles', N'U') IS NULL
CREATE TABLE [dbo].[AspNetUserRoles] (
    [UserId] NVARCHAR(450) NOT NULL REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE CASCADE,
    [RoleId] NVARCHAR(450) NOT NULL REFERENCES [dbo].[AspNetRoles]([Id]) ON DELETE CASCADE,
    PRIMARY KEY ([UserId], [RoleId])
);
IF OBJECT_ID(N'dbo.AspNetUserTokens', N'U') IS NULL
CREATE TABLE [dbo].[AspNetUserTokens] (
    [UserId] NVARCHAR(450) NOT NULL REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE CASCADE,
    [LoginProvider] NVARCHAR(450) NOT NULL,
    [Name] NVARCHAR(450) NOT NULL,
    [Value] NVARCHAR(MAX) NULL,
    PRIMARY KEY ([UserId], [LoginProvider], [Name])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'RoleNameIndex' AND object_id = OBJECT_ID(N'dbo.AspNetRoles'))
    CREATE UNIQUE INDEX [RoleNameIndex] ON [dbo].[AspNetRoles]([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UserNameIndex' AND object_id = OBJECT_ID(N'dbo.AspNetUsers'))
    CREATE UNIQUE INDEX [UserNameIndex] ON [dbo].[AspNetUsers]([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'EmailIndex' AND object_id = OBJECT_ID(N'dbo.AspNetUsers'))
    CREATE INDEX [EmailIndex] ON [dbo].[AspNetUsers]([NormalizedEmail]);
IF OBJECT_ID(N'dbo.SchemaVersion', N'U') IS NULL
CREATE TABLE [dbo].[SchemaVersion] (
    [Version] NVARCHAR(200) NOT NULL PRIMARY KEY,
    [AppliedAtUtc] DATETIMEOFFSET NOT NULL
);

IF OBJECT_ID(N'dbo.OrganizationalUnit', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[OrganizationalUnit] (
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [ParentUnitId] UNIQUEIDENTIFIER NULL,
    [HierarchyPath] NVARCHAR(MAX) NOT NULL,
    [HierarchyPathText] NVARCHAR(256) NOT NULL,
    [UnitCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [LevelStage] TINYINT NOT NULL,
    [UnitType] NVARCHAR(100) NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NULL,
    [RegionCode] NVARCHAR(100) NULL,
    [BranchId] UNIQUEIDENTIFIER NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [CostCenterCode] NVARCHAR(100) NULL,
    [ReportingUnitId] UNIQUEIDENTIFIER NULL,
    [EffectiveFrom] DATETIME2 NOT NULL,
    [EffectiveTo] DATETIME2 NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(256) NOT NULL,
    [ModifiedAtUtc] DATETIMEOFFSET NULL,
    [ModifiedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_OrganizationalUnit] PRIMARY KEY ([UnitId])
);
END;

IF OBJECT_ID(N'dbo.Employee', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Employee] (
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [HrExternalId] NVARCHAR(256) NOT NULL,
    [FullNameEn] NVARCHAR(256) NOT NULL,
    [FullNameAm] NVARCHAR(256) NULL,
    [Email] NVARCHAR(256) NULL,
    [JobPositionId] UNIQUEIDENTIFIER NULL,
    [EmploymentStatus] NVARCHAR(100) NOT NULL,
    [HireDate] DATETIME2 NULL,
    [PreferredCalendar] NVARCHAR(256) NOT NULL,
    [PreferredLanguage] NVARCHAR(256) NOT NULL,
    [SupervisorEmployeeId] UNIQUEIDENTIFIER NULL,
    [PrimaryUnitId] UNIQUEIDENTIFIER NULL,
    [BranchId] UNIQUEIDENTIFIER NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [CostCenterCode] NVARCHAR(100) NULL,
    [EmploymentType] NVARCHAR(100) NULL,
    [GradeCode] NVARCHAR(100) NULL,
    [WorkLocation] NVARCHAR(256) NULL,
    [FtePct] DECIMAL(9,4) NOT NULL,
    [TerminationDate] DATETIME2 NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [LastHrSyncAtUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [ModifiedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_Employee] PRIMARY KEY ([EmployeeId])
);
END;

IF OBJECT_ID(N'dbo.JobPosition', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[JobPosition] (
    [JobPositionId] UNIQUEIDENTIFIER NOT NULL,
    [PositionCode] NVARCHAR(256) NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [TitleAm] NVARCHAR(256) NULL,
    [JobFamilyId] UNIQUEIDENTIFIER NULL,
    [IsManagerial] BIT NOT NULL,
    [DefaultCompetencyWeightPct] DECIMAL(9,4) NOT NULL,
    [IsActive] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_JobPosition] PRIMARY KEY ([JobPositionId])
);
END;

IF OBJECT_ID(N'dbo.JobFamily', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[JobFamily] (
    [JobFamilyId] UNIQUEIDENTIFIER NOT NULL,
    [FamilyCode] NVARCHAR(256) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [BetaResultsPct] DECIMAL(9,4) NOT NULL,
    [BetaCompetencyPct] DECIMAL(9,4) NOT NULL,
    [BetaMultiRaterPct] DECIMAL(18,4) NOT NULL,
    [IsActive] BIT NOT NULL,
    CONSTRAINT [PK_JobFamily] PRIMARY KEY ([JobFamilyId])
);
END;

IF OBJECT_ID(N'dbo.EmployeeAssignment', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[EmployeeAssignment] (
    [AssignmentId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [SupervisorId] UNIQUEIDENTIFIER NULL,
    [AssignmentType] NVARCHAR(100) NOT NULL,
    [AllocationPct] DECIMAL(9,4) NOT NULL,
    [IsPrimaryScorecard] BIT NOT NULL,
    [EffectiveFrom] DATETIME2 NOT NULL,
    [EffectiveTo] DATETIME2 NULL,
    [AssignmentReason] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_EmployeeAssignment] PRIMARY KEY ([AssignmentId])
);
END;

IF OBJECT_ID(N'dbo.AspNetUserLink', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[AspNetUserLink] (
    [LinkId] UNIQUEIDENTIFIER NOT NULL,
    [UserId] NVARCHAR(256) NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NULL,
    [AuthorizedOrgPathPrefix] NVARCHAR(MAX) NULL,
    [ScopeLevelStageMax] TINYINT NULL,
    [IsDelegationContext] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_AspNetUserLink] PRIMARY KEY ([LinkId])
);
END;

IF OBJECT_ID(N'dbo.RoleScopeAssignment', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[RoleScopeAssignment] (
    [RoleScopeId] UNIQUEIDENTIFIER NOT NULL,
    [UserId] NVARCHAR(256) NOT NULL,
    [RoleName] NVARCHAR(256) NOT NULL,
    [ScopeUnitId] UNIQUEIDENTIFIER NULL,
    [ScopePathPrefix] NVARCHAR(MAX) NULL,
    [EffectiveFrom] DATETIMEOFFSET NOT NULL,
    [EffectiveTo] DATETIMEOFFSET NULL,
    [BranchId] UNIQUEIDENTIFIER NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [GrantedBy] NVARCHAR(256) NOT NULL,
    CONSTRAINT [PK_RoleScopeAssignment] PRIMARY KEY ([RoleScopeId])
);
END;

IF OBJECT_ID(N'dbo.PlanningCycle', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[PlanningCycle] (
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [FiscalYearLabel] NVARCHAR(256) NOT NULL,
    [CalendarType] NVARCHAR(100) NOT NULL,
    [StartDateUtc] DATETIMEOFFSET NOT NULL,
    [EndDateUtc] DATETIMEOFFSET NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CapPolicyDefaultPct] DECIMAL(9,4) NOT NULL,
    [WeightTolerancePct] DECIMAL(9,4) NOT NULL,
    [FinalizationCompletenessGatePct] DECIMAL(9,4) NOT NULL,
    [PipTriggerThresholdPct] DECIMAL(9,4) NOT NULL,
    [AdvisoryWarningThresholdPct] DECIMAL(9,4) NOT NULL,
    [ParentCycleId] UNIQUEIDENTIFIER NULL,
    [SourceCycleId] UNIQUEIDENTIFIER NULL,
    [PlanCode] NVARCHAR(100) NULL,
    [PlanType] NVARCHAR(100) NOT NULL,
    [OwnerUnitId] UNIQUEIDENTIFIER NULL,
    [Description] NVARCHAR(MAX) NULL,
    [VersionNo] INT NOT NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    [ActivatedAtUtc] DATETIMEOFFSET NULL,
    [ClosedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_PlanningCycle] PRIMARY KEY ([CycleId])
);
END;

IF OBJECT_ID(N'dbo.FiscalPeriod', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[FiscalPeriod] (
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodCode] NVARCHAR(100) NOT NULL,
    [PeriodType] NVARCHAR(100) NOT NULL,
    [SequenceNo] INT NOT NULL,
    [LabelEn] NVARCHAR(256) NOT NULL,
    [LabelAm] NVARCHAR(256) NULL,
    [StartDateUtc] DATETIMEOFFSET NOT NULL,
    [EndDateUtc] DATETIMEOFFSET NOT NULL,
    [MonthsFrom] TINYINT NOT NULL,
    [MonthsTo] TINYINT NOT NULL,
    [SubmissionOpensAtUtc] DATETIMEOFFSET NULL,
    [SubmissionClosesAtUtc] DATETIMEOFFSET NULL,
    [IsLocked] BIT NOT NULL,
    CONSTRAINT [PK_FiscalPeriod] PRIMARY KEY ([PeriodId])
);
END;

IF OBJECT_ID(N'dbo.Perspective', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Perspective] (
    [PerspectiveId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PerspectiveCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [WeightPct] DECIMAL(9,4) NOT NULL,
    [DisplayOrder] TINYINT NOT NULL,
    [IsActive] BIT NOT NULL,
    [SourcePerspectiveId] UNIQUEIDENTIFIER NULL,
    [IsInheritedConfig] BIT NOT NULL,
    [IsLocallyOverridden] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_Perspective] PRIMARY KEY ([PerspectiveId])
);
END;

IF OBJECT_ID(N'dbo.StrategicObjective', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[StrategicObjective] (
    [ObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PerspectiveId] UNIQUEIDENTIFIER NOT NULL,
    [OwnerUnitId] UNIQUEIDENTIFIER NOT NULL,
    [ThemeId] UNIQUEIDENTIFIER NULL,
    [ObjectiveCode] NVARCHAR(100) NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [TitleAm] NVARCHAR(256) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [WeightPct] DECIMAL(9,4) NOT NULL,
    [ApprovalStatus] NVARCHAR(100) NOT NULL,
    [VersionNo] INT NOT NULL,
    [SupersedesObjectiveId] UNIQUEIDENTIFIER NULL,
    [SourceObjectiveId] UNIQUEIDENTIFIER NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [IsInheritedConfig] BIT NOT NULL,
    [IsLocallyOverridden] BIT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [ApprovedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_StrategicObjective] PRIMARY KEY ([ObjectiveId])
);
END;

IF OBJECT_ID(N'dbo.KPI', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KPI] (
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [KpiCode] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [KpiType] NVARCHAR(100) NOT NULL,
    [Direction] NVARCHAR(256) NOT NULL,
    [AccumulationMethod] NVARCHAR(256) NOT NULL,
    [UnitOfMeasure] NVARCHAR(256) NOT NULL,
    [CurrencyCode] NVARCHAR(100) NULL,
    [BaselineValue] DECIMAL(18,6) NULL,
    [AnnualTargetValue] DECIMAL(18,6) NULL,
    [IsBaselineRelative] BIT NOT NULL,
    [WeightPct] DECIMAL(9,4) NOT NULL,
    [FloorPct] DECIMAL(9,4) NOT NULL,
    [CapPct] DECIMAL(9,4) NOT NULL,
    [ToleranceInner] DECIMAL(9,4) NULL,
    [ToleranceOuter] DECIMAL(9,4) NULL,
    [ZeroTargetPenaltyScale] DECIMAL(18,6) NULL,
    [LateCreditPct] DECIMAL(9,4) NULL,
    [EvidenceRequired] NVARCHAR(256) NOT NULL,
    [AllowedFileTypes] NVARCHAR(100) NULL,
    [MinVerificationLevel] NVARCHAR(100) NOT NULL,
    [SourceResultId] UNIQUEIDENTIFIER NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [CurrentFormulaVersionId] UNIQUEIDENTIFIER NULL,
    [RowVersion] ROWVERSION NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NULL,
    [ModifiedAtUtc] DATETIMEOFFSET NULL,
    [MeasurementFrequency] NVARCHAR(256) NULL,
    [TargetStartDateUtc] DATETIMEOFFSET NULL,
    [TargetCompletionDateUtc] DATETIMEOFFSET NULL,
    [MeasurementStartDateUtc] DATETIMEOFFSET NULL,
    [MeasurementEndDateUtc] DATETIMEOFFSET NULL,
    [Category] NVARCHAR(256) NULL,
    [IsLeadingIndicator] BIT NOT NULL,
    [OwnerUnitId] UNIQUEIDENTIFIER NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [SourceKpiId] UNIQUEIDENTIFIER NULL,
    [IsInheritedConfig] BIT NOT NULL,
    [IsLocallyOverridden] BIT NOT NULL,
    CONSTRAINT [PK_KPI] PRIMARY KEY ([KpiId])
);
END;

IF OBJECT_ID(N'dbo.KPIFormulaVersion', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KPIFormulaVersion] (
    [FormulaVersionId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [VersionNo] INT NOT NULL,
    [ExpressionAst] NVARCHAR(MAX) NOT NULL,
    [ExpressionText] NVARCHAR(MAX) NOT NULL,
    [Direction] NVARCHAR(256) NOT NULL,
    [AccumulationMethod] NVARCHAR(256) NOT NULL,
    [FloorPct] DECIMAL(9,4) NOT NULL,
    [CapPct] DECIMAL(9,4) NOT NULL,
    [ToleranceInner] DECIMAL(9,4) NULL,
    [ToleranceOuter] DECIMAL(9,4) NULL,
    [ZeroTargetPenaltyScale] DECIMAL(18,6) NULL,
    [LateCreditPct] DECIMAL(9,4) NULL,
    [EffectiveFromPeriodId] UNIQUEIDENTIFIER NULL,
    [ApprovedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_KPIFormulaVersion] PRIMARY KEY ([FormulaVersionId])
);
END;

IF OBJECT_ID(N'dbo.KPIMilestone', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[KPIMilestone] (
    [MilestoneId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [TitleEn] NVARCHAR(256) NOT NULL,
    [TitleAm] NVARCHAR(256) NULL,
    [WeightPct] DECIMAL(9,4) NOT NULL,
    [DueDateUtc] DATETIMEOFFSET NOT NULL,
    [CompletionFactorPct] DECIMAL(9,4) NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [VerifiedBy] NVARCHAR(256) NULL,
    CONSTRAINT [PK_KPIMilestone] PRIMARY KEY ([MilestoneId])
);
END;

IF OBJECT_ID(N'dbo.ObjectiveCascadingLink', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ObjectiveCascadingLink] (
    [LinkId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [ParentObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [ChildObjectiveId] UNIQUEIDENTIFIER NOT NULL,
    [ParentKpiId] UNIQUEIDENTIFIER NULL,
    [ChildKpiId] UNIQUEIDENTIFIER NULL,
    [CascadeMode] NVARCHAR(256) NOT NULL,
    [ContributionWeightPct] DECIMAL(9,4) NOT NULL,
    [AllocatedTargetValue] DECIMAL(18,6) NULL,
    [AllocationSharePct] DECIMAL(9,4) NULL,
    [SourceResultId] UNIQUEIDENTIFIER NULL,
    [ApprovalStatus] NVARCHAR(100) NOT NULL,
    [EffectiveFrom] DATETIME2 NOT NULL,
    [EffectiveTo] DATETIME2 NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ObjectiveCascadingLink] PRIMARY KEY ([LinkId])
);
END;

IF OBJECT_ID(N'dbo.UnitScoreCompositionPolicy', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[UnitScoreCompositionPolicy] (
    [PolicyId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [LevelStage] TINYINT NOT NULL,
    [AlphaDirectPct] DECIMAL(9,4) NOT NULL,
    [AlphaRollupPct] DECIMAL(9,4) NOT NULL,
    [AlphaSharedPct] DECIMAL(9,4) NOT NULL,
    [ManagerOwnWeightMinPct] DECIMAL(9,4) NOT NULL,
    [EffectiveFrom] DATETIME2 NOT NULL,
    [EffectiveTo] DATETIME2 NULL,
    CONSTRAINT [PK_UnitScoreCompositionPolicy] PRIMARY KEY ([PolicyId])
);
END;

IF OBJECT_ID(N'dbo.PerformanceActual', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[PerformanceActual] (
    [ActualId] UNIQUEIDENTIFIER NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [TargetValue] DECIMAL(18,6) NULL,
    [BaselineValue] DECIMAL(18,6) NULL,
    [RawActualValue] DECIMAL(18,6) NULL,
    [VolumeWeight] DECIMAL(9,4) NULL,
    [QualifierValue] NVARCHAR(256) NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [AchievementPct] DECIMAL(9,4) NULL,
    [FormulaVersionId] UNIQUEIDENTIFIER NULL,
    [AnomalyFlagsJson] NVARCHAR(MAX) NULL,
    [OfflineCapturedAtUtc] DATETIMEOFFSET NULL,
    [ServerReceivedAtUtc] DATETIMEOFFSET NULL,
    [SubmittedBy] NVARCHAR(256) NULL,
    [SubmittedAtUtc] DATETIMEOFFSET NULL,
    [SourceSystem] NVARCHAR(256) NULL,
    [SourceRecordId] NVARCHAR(256) NULL,
    [SupersedesActualId] UNIQUEIDENTIFIER NULL,
    [VerifiedBy] NVARCHAR(256) NULL,
    [VerifiedAtUtc] DATETIMEOFFSET NULL,
    [RejectionReason] NVARCHAR(MAX) NULL,
    [VerificationLevel] NVARCHAR(100) NOT NULL,
    [VerificationStatus] NVARCHAR(100) NULL,
    [SlaDueAtUtc] DATETIMEOFFSET NULL,
    [EscalatedAtUtc] DATETIMEOFFSET NULL,
    [IsLocked] BIT NOT NULL,
    [ReopenedBy] NVARCHAR(256) NULL,
    [ReopenedAtUtc] DATETIMEOFFSET NULL,
    [ReopenReason] NVARCHAR(MAX) NULL,
    [VerificationComment] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_PerformanceActual] PRIMARY KEY ([ActualId])
);
END;

IF OBJECT_ID(N'dbo.OperationalTask', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[OperationalTask] (
    [TaskId] UNIQUEIDENTIFIER NOT NULL,
    [UnitId] UNIQUEIDENTIFIER NOT NULL,
    [LinkedKpiId] UNIQUEIDENTIFIER NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [Description] NVARCHAR(MAX) NULL,
    [IsUnplanned] BIT NOT NULL,
    [AssignedToEmployeeId] UNIQUEIDENTIFIER NULL,
    [AssignedByManagerId] UNIQUEIDENTIFIER NOT NULL,
    [DueDateUtc] DATETIMEOFFSET NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [Priority] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_OperationalTask] PRIMARY KEY ([TaskId])
);
END;

IF OBJECT_ID(N'dbo.EvidenceDocument', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[EvidenceDocument] (
    [EvidenceId] UNIQUEIDENTIFIER NOT NULL,
    [ActualId] UNIQUEIDENTIFIER NULL,
    [TaskId] UNIQUEIDENTIFIER NULL,
    [StorageBlobUri] NVARCHAR(MAX) NOT NULL,
    [Sha256Hash] NVARCHAR(256) NOT NULL,
    [OriginalFileName] NVARCHAR(256) NOT NULL,
    [MimeType] NVARCHAR(100) NOT NULL,
    [FileSizeBytes] BIGINT NOT NULL,
    [IsRestricted] BIT NOT NULL,
    [GeoLat] DECIMAL(18,6) NULL,
    [GeoLng] DECIMAL(18,6) NULL,
    [UploadedBy] NVARCHAR(256) NOT NULL,
    [UploadedAtUtc] DATETIMEOFFSET NOT NULL,
    [TamperStatus] NVARCHAR(100) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_EvidenceDocument] PRIMARY KEY ([EvidenceId])
);
END;

IF OBJECT_ID(N'dbo.EvidenceCustodyLog', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[EvidenceCustodyLog] (
    [CustodyId] BIGINT IDENTITY(1,1) NOT NULL,
    [EvidenceId] UNIQUEIDENTIFIER NOT NULL,
    [EventType] NVARCHAR(100) NOT NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [PrincipalUserId] NVARCHAR(256) NULL,
    [CorrelationId] UNIQUEIDENTIFIER NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_EvidenceCustodyLog] PRIMARY KEY ([CustodyId])
);
END;

IF OBJECT_ID(N'dbo.ScorecardSnapshot', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ScorecardSnapshot] (
    [SnapshotId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [SnapshotVersion] INT NOT NULL,
    [ParentSnapshotId] UNIQUEIDENTIFIER NULL,
    [ResultsScore] DECIMAL(9,4) NULL,
    [CompetencyScore] DECIMAL(9,4) NULL,
    [MultiRaterScore] DECIMAL(18,4) NULL,
    [PreCalibrationScore] DECIMAL(9,4) NULL,
    [FinalScore] DECIMAL(9,4) NOT NULL,
    [FinalRating] TINYINT NOT NULL,
    [CompletenessPct] DECIMAL(9,4) NOT NULL,
    [ProvisionalScore] DECIMAL(9,4) NULL,
    [ConservativeFloorScore] DECIMAL(9,4) NULL,
    [PayloadJson] NVARCHAR(MAX) NOT NULL,
    [PayloadSha256] NVARCHAR(MAX) NOT NULL,
    [FinalizedBy] NVARCHAR(256) NOT NULL,
    [FinalizedAtUtc] DATETIMEOFFSET NOT NULL,
    [FinalizationReason] NVARCHAR(MAX) NULL,
    [IsWaivedCompleteness] BIT NOT NULL,
    CONSTRAINT [PK_ScorecardSnapshot] PRIMARY KEY ([SnapshotId])
);
END;

IF OBJECT_ID(N'dbo.SnapshotKpiLine', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SnapshotKpiLine] (
    [LineId] UNIQUEIDENTIFIER NOT NULL,
    [SnapshotId] UNIQUEIDENTIFIER NOT NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [LineType] NVARCHAR(100) NOT NULL,
    [TargetValue] DECIMAL(18,6) NULL,
    [ActualValue] DECIMAL(18,6) NULL,
    [AchievementPct] DECIMAL(9,4) NULL,
    [WeightPct] DECIMAL(9,4) NULL,
    [ContributionPoints] DECIMAL(9,4) NULL,
    CONSTRAINT [PK_SnapshotKpiLine] PRIMARY KEY ([LineId])
);
END;

IF OBJECT_ID(N'dbo.CompetencyFramework', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompetencyFramework] (
    [FrameworkId] UNIQUEIDENTIFIER NOT NULL,
    [JobFamilyId] UNIQUEIDENTIFIER NOT NULL,
    [VersionNo] INT NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [EffectiveFromPeriodId] UNIQUEIDENTIFIER NULL,
    CONSTRAINT [PK_CompetencyFramework] PRIMARY KEY ([FrameworkId])
);
END;

IF OBJECT_ID(N'dbo.CompetencyItem', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompetencyItem] (
    [ItemId] UNIQUEIDENTIFIER NOT NULL,
    [FrameworkId] UNIQUEIDENTIFIER NOT NULL,
    [Code] NVARCHAR(100) NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [WeightPct] DECIMAL(9,4) NOT NULL,
    [Anchor1Text] NVARCHAR(MAX) NULL,
    [Anchor2Text] NVARCHAR(MAX) NULL,
    [Anchor3Text] NVARCHAR(MAX) NULL,
    [Anchor4Text] NVARCHAR(MAX) NULL,
    [Anchor5Text] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_CompetencyItem] PRIMARY KEY ([ItemId])
);
END;

IF OBJECT_ID(N'dbo.CompetencyAssessment', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CompetencyAssessment] (
    [AssessmentId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [ItemId] UNIQUEIDENTIFIER NOT NULL,
    [AssessorEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [RaterType] NVARCHAR(100) NOT NULL,
    [RatingValue] TINYINT NOT NULL,
    [MappedPct] DECIMAL(9,4) NOT NULL,
    [Comment] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_CompetencyAssessment] PRIMARY KEY ([AssessmentId])
);
END;

IF OBJECT_ID(N'dbo.CalibrationSession', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CalibrationSession] (
    [SessionId] UNIQUEIDENTIFIER NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [ScopeUnitId] UNIQUEIDENTIFIER NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [ModeratorUserId] NVARCHAR(256) NOT NULL,
    [LockedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_CalibrationSession] PRIMARY KEY ([SessionId])
);
END;

IF OBJECT_ID(N'dbo.CalibrationAdjustment', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[CalibrationAdjustment] (
    [AdjustmentId] UNIQUEIDENTIFIER NOT NULL,
    [SessionId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NOT NULL,
    [PreCalibrationScore] DECIMAL(9,4) NOT NULL,
    [AdjustmentDeltaPct] DECIMAL(9,4) NOT NULL,
    [PostCalibrationScore] DECIMAL(9,4) NOT NULL,
    [Justification] NVARCHAR(256) NOT NULL,
    [AdjustedBy] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_CalibrationAdjustment] PRIMARY KEY ([AdjustmentId])
);
END;

IF OBJECT_ID(N'dbo.ImprovementPlan', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ImprovementPlan] (
    [PipId] UNIQUEIDENTIFIER NOT NULL,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [SnapshotId] UNIQUEIDENTIFIER NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [TriggerType] NVARCHAR(100) NOT NULL,
    [TriggerScore] DECIMAL(9,4) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [OpenedAtUtc] DATETIMEOFFSET NOT NULL,
    [DueDateUtc] DATETIMEOFFSET NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_ImprovementPlan] PRIMARY KEY ([PipId])
);
END;

IF OBJECT_ID(N'dbo.ImprovementPlanAction', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ImprovementPlanAction] (
    [ActionId] UNIQUEIDENTIFIER NOT NULL,
    [PipId] UNIQUEIDENTIFIER NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [OwnerEmployeeId] UNIQUEIDENTIFIER NULL,
    [DueDateUtc] DATETIMEOFFSET NOT NULL,
    [CompletionPct] DECIMAL(9,4) NOT NULL,
    [EvidenceId] UNIQUEIDENTIFIER NULL,
    [Status] NVARCHAR(100) NOT NULL,
    CONSTRAINT [PK_ImprovementPlanAction] PRIMARY KEY ([ActionId])
);
END;

IF OBJECT_ID(N'dbo.WorkflowInstance', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[WorkflowInstance] (
    [WorkflowInstanceId] UNIQUEIDENTIFIER NOT NULL,
    [WorkflowType] NVARCHAR(100) NOT NULL,
    [EntityType] NVARCHAR(100) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NOT NULL,
    [CurrentStepCode] NVARCHAR(100) NOT NULL,
    [Status] NVARCHAR(100) NOT NULL,
    [SubmittedByUserId] NVARCHAR(256) NOT NULL,
    [CurrentAssigneeUserId] NVARCHAR(256) NULL,
    [SlaDueAtUtc] DATETIMEOFFSET NULL,
    [BusinessHoursElapsed] DECIMAL(9,4) NULL,
    [CorrelationId] UNIQUEIDENTIFIER NOT NULL,
    [WorkflowDefinitionId] UNIQUEIDENTIFIER NULL,
    [StepIndex] INT NOT NULL,
    [QuorumRequired] INT NOT NULL,
    [ApprovalsReceived] INT NOT NULL,
    [EscalationLevel] INT NOT NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_WorkflowInstance] PRIMARY KEY ([WorkflowInstanceId])
);
END;

IF OBJECT_ID(N'dbo.WorkflowActionLog', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[WorkflowActionLog] (
    [ActionLogId] BIGINT IDENTITY(1,1) NOT NULL,
    [WorkflowInstanceId] UNIQUEIDENTIFIER NOT NULL,
    [FromStep] NVARCHAR(256) NULL,
    [ToStep] NVARCHAR(256) NOT NULL,
    [Action] NVARCHAR(256) NOT NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [PrincipalUserId] NVARCHAR(256) NULL,
    [Comment] NVARCHAR(MAX) NULL,
    [SlaPaused] BIT NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_WorkflowActionLog] PRIMARY KEY ([ActionLogId])
);
END;

IF OBJECT_ID(N'dbo.Delegation', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Delegation] (
    [DelegationId] UNIQUEIDENTIFIER NOT NULL,
    [DelegatorUserId] NVARCHAR(256) NOT NULL,
    [DelegateUserId] NVARCHAR(256) NOT NULL,
    [ScopeUnitId] UNIQUEIDENTIFIER NULL,
    [EffectiveFromUtc] DATETIMEOFFSET NOT NULL,
    [EffectiveToUtc] DATETIMEOFFSET NOT NULL,
    [IsActive] BIT NOT NULL,
    [Reason] NVARCHAR(MAX) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_Delegation] PRIMARY KEY ([DelegationId])
);
END;

IF OBJECT_ID(N'dbo.Notification', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Notification] (
    [NotificationId] UNIQUEIDENTIFIER NOT NULL,
    [UserId] NVARCHAR(256) NOT NULL,
    [Category] NVARCHAR(256) NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [Body] NVARCHAR(MAX) NULL,
    [LinkUrl] NVARCHAR(MAX) NULL,
    [IsRead] BIT NOT NULL,
    [ReadAtUtc] DATETIMEOFFSET NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CorrelationId] UNIQUEIDENTIFIER NULL,
    [Channel] NVARCHAR(100) NOT NULL,
    [TemplateCode] NVARCHAR(MAX) NULL,
    [Priority] TINYINT NOT NULL,
    CONSTRAINT [PK_Notification] PRIMARY KEY ([NotificationId])
);
END;

IF OBJECT_ID(N'dbo.ScoreAuditTrail', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[ScoreAuditTrail] (
    [AuditId] UNIQUEIDENTIFIER NOT NULL,
    [EventSeq] BIGINT NULL,
    [CorrelationId] UNIQUEIDENTIFIER NOT NULL,
    [CascadeStage] TINYINT NULL,
    [EntityType] NVARCHAR(100) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NOT NULL,
    [EventType] NVARCHAR(100) NOT NULL,
    [ActorUserId] NVARCHAR(256) NOT NULL,
    [PrincipalUserId] NVARCHAR(256) NULL,
    [FormulaVersionId] UNIQUEIDENTIFIER NULL,
    [PolicyHash] NVARCHAR(256) NULL,
    [BeforePayloadJson] NVARCHAR(MAX) NULL,
    [AfterPayloadJson] NVARCHAR(MAX) NOT NULL,
    [ScoreDelta] DECIMAL(9,4) NULL,
    [PrevEntrySha256] NVARCHAR(256) NOT NULL,
    [EntrySha256] NVARCHAR(256) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    CONSTRAINT [PK_ScoreAuditTrail] PRIMARY KEY ([AuditId])
);
END;

IF OBJECT_ID(N'dbo.TransactionalOutbox', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[TransactionalOutbox] (
    [OutboxId] UNIQUEIDENTIFIER NOT NULL,
    [EventType] NVARCHAR(100) NOT NULL,
    [AggregateType] NVARCHAR(100) NOT NULL,
    [AggregateId] UNIQUEIDENTIFIER NOT NULL,
    [PayloadJson] NVARCHAR(MAX) NOT NULL,
    [OccurredAtUtc] DATETIMEOFFSET NOT NULL,
    [DispatchStatus] NVARCHAR(100) NOT NULL,
    [Attempts] INT NOT NULL,
    [NextAttemptAtUtc] DATETIMEOFFSET NULL,
    [DispatchedAtUtc] DATETIMEOFFSET NULL,
    [LastError] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_TransactionalOutbox] PRIMARY KEY ([OutboxId])
);
END;

IF OBJECT_ID(N'dbo.IntegrationRegistry', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[IntegrationRegistry] (
    [IntegrationId] UNIQUEIDENTIFIER NOT NULL,
    [SystemCode] NVARCHAR(256) NOT NULL,
    [DisplayName] NVARCHAR(256) NOT NULL,
    [BaseUrl] NVARCHAR(MAX) NULL,
    [ClientId] NVARCHAR(256) NULL,
    [IsEnabled] BIT NOT NULL,
    [LastSyncAtUtc] DATETIMEOFFSET NULL,
    [LastSyncStatus] NVARCHAR(100) NULL,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [PK_IntegrationRegistry] PRIMARY KEY ([IntegrationId])
);
END;

IF OBJECT_ID(N'dbo.SyncBatchReport', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SyncBatchReport] (
    [BatchId] UNIQUEIDENTIFIER NOT NULL,
    [IntegrationId] UNIQUEIDENTIFIER NULL,
    [StartedAtUtc] DATETIMEOFFSET NOT NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [RecordsReceived] INT NOT NULL,
    [RecordsAccepted] INT NOT NULL,
    [RecordsRejected] INT NOT NULL,
    [ErrorReportJson] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(100) NOT NULL,
    CONSTRAINT [PK_SyncBatchReport] PRIMARY KEY ([BatchId])
);
END;

IF OBJECT_ID(N'dbo.LegalHold', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[LegalHold] (
    [LegalHoldId] UNIQUEIDENTIFIER NOT NULL,
    [SubjectType] NVARCHAR(100) NOT NULL,
    [SubjectId] UNIQUEIDENTIFIER NULL,
    [Reason] NVARCHAR(MAX) NOT NULL,
    [PlacedBy] NVARCHAR(256) NOT NULL,
    [PlacedAtUtc] DATETIMEOFFSET NOT NULL,
    [ReleasedBy] NVARCHAR(256) NULL,
    [ReleasedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_LegalHold] PRIMARY KEY ([LegalHoldId])
);
END;

IF OBJECT_ID(N'dbo.EthiopianHoliday', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[EthiopianHoliday] (
    [HolidayId] UNIQUEIDENTIFIER NOT NULL,
    [HolidayDate] DATETIME2 NOT NULL,
    [NameEn] NVARCHAR(256) NOT NULL,
    [NameAm] NVARCHAR(256) NULL,
    [IsRecurringAnnual] BIT NOT NULL,
    [YearKey] INT NULL,
    CONSTRAINT [PK_EthiopianHoliday] PRIMARY KEY ([HolidayId])
);
END;

IF OBJECT_ID(N'dbo.SystemPolicy', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[SystemPolicy] (
    [PolicyKey] NVARCHAR(256) NOT NULL,
    [PolicyValueJson] NVARCHAR(MAX) NOT NULL,
    [ValueType] NVARCHAR(100) NOT NULL,
    [Description] NVARCHAR(MAX) NULL,
    [VersionNo] INT NOT NULL,
    [ModifiedBy] NVARCHAR(256) NULL,
    [ModifiedAtUtc] DATETIMEOFFSET NULL,
    CONSTRAINT [PK_SystemPolicy] PRIMARY KEY ([PolicyKey])
);
END;

IF OBJECT_ID(N'dbo.Announcement', N'U') IS NULL
BEGIN
CREATE TABLE [dbo].[Announcement] (
    [AnnouncementId] UNIQUEIDENTIFIER NOT NULL,
    [Title] NVARCHAR(256) NOT NULL,
    [Body] NVARCHAR(MAX) NOT NULL,
    [Severity] NVARCHAR(256) NOT NULL,
    [ShowsFromUtc] DATETIMEOFFSET NOT NULL,
    [ShowsToUtc] DATETIMEOFFSET NULL,
    [TargetRole] NVARCHAR(256) NULL,
    [IsDismissible] BIT NOT NULL,
    CONSTRAINT [PK_Announcement] PRIMARY KEY ([AnnouncementId])
);
END;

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

