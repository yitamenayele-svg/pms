-- 006: Enterprise Schema v4.0 Enhancements (idempotent, GO-free for DatabaseMigrator)
-- Extends existing dbo.* operational tables and adds all 16 Enterprise Schema v4.0
-- capabilities: Region/JobGrade/ReportingLine/OrgClosureNode, Multi-Currency & FiscalCalendar,
-- ScoreCalculationRun/ScorecardLine/Scorecard/WeightingRule/ScoringBand, CascadeMap/Run/Lineage,
-- Data Quality ValidationRule/DataLoadBatch/ValidationResult, PeerGroup/Benchmark,
-- StrategyMapVersion + PosX/PosY/LayoutVersion, AlertRule/Translation/UserOrgAccess/Approval,
-- analytical views, cycle-prevention trigger, and RLS predicate helper.

IF SCHEMA_ID(N'sec') IS NULL EXEC(N'CREATE SCHEMA [sec]');
IF SCHEMA_ID(N'rpt') IS NULL EXEC(N'CREATE SCHEMA [rpt]');

-- ===========================================================================
-- 1. Extend Existing dbo.* Tables with v4.0 Columns (Additive & Nullable/Defaulted)
-- ===========================================================================
IF COL_LENGTH(N'dbo.LegalEntity', N'ParentLegalEntityId') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [ParentLegalEntityId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'EntityType') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [EntityType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_LE_EntityType_v4] DEFAULT N'Subsidiary';
IF COL_LENGTH(N'dbo.LegalEntity', N'RegistrationNo') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [RegistrationNo] NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'TaxId') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [TaxId] NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'ReportingCurrencyId') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [ReportingCurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'DefaultTimeZoneId') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [DefaultTimeZoneId] NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'ValidFrom') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [ValidFrom] DATE NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'ValidTo') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [ValidTo] DATE NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'ArchivedAtUtc') IS NULL ALTER TABLE [dbo].[LegalEntity] ADD [ArchivedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.Branch', N'RegionId') IS NULL ALTER TABLE [dbo].[Branch] ADD [RegionId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Branch', N'ParentBranchId') IS NULL ALTER TABLE [dbo].[Branch] ADD [ParentBranchId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Branch', N'CurrencyId') IS NULL ALTER TABLE [dbo].[Branch] ADD [CurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Branch', N'TimeZoneId') IS NULL ALTER TABLE [dbo].[Branch] ADD [TimeZoneId] NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.Branch', N'ValidFrom') IS NULL ALTER TABLE [dbo].[Branch] ADD [ValidFrom] DATE NULL;
IF COL_LENGTH(N'dbo.Branch', N'ValidTo') IS NULL ALTER TABLE [dbo].[Branch] ADD [ValidTo] DATE NULL;
IF COL_LENGTH(N'dbo.Branch', N'ArchivedAtUtc') IS NULL ALTER TABLE [dbo].[Branch] ADD [ArchivedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.CostCenter', N'BranchId') IS NULL ALTER TABLE [dbo].[CostCenter] ADD [BranchId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.CostCenter', N'ParentCostCenterId') IS NULL ALTER TABLE [dbo].[CostCenter] ADD [ParentCostCenterId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.CostCenter', N'ValidFrom') IS NULL ALTER TABLE [dbo].[CostCenter] ADD [ValidFrom] DATE NULL;
IF COL_LENGTH(N'dbo.CostCenter', N'ValidTo') IS NULL ALTER TABLE [dbo].[CostCenter] ADD [ValidTo] DATE NULL;
IF COL_LENGTH(N'dbo.CostCenter', N'ArchivedAtUtc') IS NULL ALTER TABLE [dbo].[CostCenter] ADD [ArchivedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.OrganizationalUnit', N'RegionId') IS NULL ALTER TABLE [dbo].[OrganizationalUnit] ADD [RegionId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.OrganizationalUnit', N'ArchivedAtUtc') IS NULL ALTER TABLE [dbo].[OrganizationalUnit] ADD [ArchivedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.Employee', N'JobGradeId') IS NULL ALTER TABLE [dbo].[Employee] ADD [JobGradeId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Employee', N'ValidFrom') IS NULL ALTER TABLE [dbo].[Employee] ADD [ValidFrom] DATE NULL;
IF COL_LENGTH(N'dbo.Employee', N'ValidTo') IS NULL ALTER TABLE [dbo].[Employee] ADD [ValidTo] DATE NULL;
IF COL_LENGTH(N'dbo.Employee', N'ArchivedAtUtc') IS NULL ALTER TABLE [dbo].[Employee] ADD [ArchivedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.ExchangeRate', N'FromCurrencyId') IS NULL ALTER TABLE [dbo].[ExchangeRate] ADD [FromCurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.ExchangeRate', N'ToCurrencyId') IS NULL ALTER TABLE [dbo].[ExchangeRate] ADD [ToCurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.ExchangeRate', N'EffectiveTo') IS NULL ALTER TABLE [dbo].[ExchangeRate] ADD [EffectiveTo] DATE NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'PosX') IS NULL ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [PosX] DECIMAL(10,2) NULL;
IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'PosY') IS NULL ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [PosY] DECIMAL(10,2) NULL;
IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'LayoutVersion') IS NULL ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [LayoutVersion] INT NULL;

IF COL_LENGTH(N'dbo.KPI', N'UnitOfMeasureId') IS NULL ALTER TABLE [dbo].[KPI] ADD [UnitOfMeasureId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.KPI', N'CurrencyId') IS NULL ALTER TABLE [dbo].[KPI] ADD [CurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.KPI', N'ValidFrom') IS NULL ALTER TABLE [dbo].[KPI] ADD [ValidFrom] DATE NULL;
IF COL_LENGTH(N'dbo.KPI', N'ValidTo') IS NULL ALTER TABLE [dbo].[KPI] ADD [ValidTo] DATE NULL;
IF COL_LENGTH(N'dbo.KPI', N'ArchivedAtUtc') IS NULL ALTER TABLE [dbo].[KPI] ADD [ArchivedAtUtc] DATETIMEOFFSET NULL;

IF COL_LENGTH(N'dbo.PerformanceActual', N'TargetValueAtCalc') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [TargetValueAtCalc] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'Variance') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [Variance] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'RAGStatus') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [RAGStatus] NVARCHAR(10) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'CurrencyId') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [CurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'CurrencyCode') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [CurrencyCode] CHAR(3) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'OriginalActualValue') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [OriginalActualValue] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'ConvertedActualValue') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [ConvertedActualValue] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'ExchangeRateUsed') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [ExchangeRateUsed] DECIMAL(18,8) NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'RateDate') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [RateDate] DATE NULL;
IF COL_LENGTH(N'dbo.PerformanceActual', N'LoadBatchId') IS NULL ALTER TABLE [dbo].[PerformanceActual] ADD [LoadBatchId] UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'CurrencyId') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [CurrencyId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'OriginalTargetValue') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [OriginalTargetValue] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'ConvertedTargetValue') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [ConvertedTargetValue] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'ExchangeRateUsed') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [ExchangeRateUsed] DECIMAL(18,8) NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'RateDate') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [RateDate] DATE NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'ThresholdGreen') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [ThresholdGreen] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'ThresholdAmber') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [ThresholdAmber] DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.KpiPeriodTarget', N'ThresholdRed') IS NULL ALTER TABLE [dbo].[KpiPeriodTarget] ADD [ThresholdRed] DECIMAL(18,4) NULL;

-- ===========================================================================
-- 2. Section 1 & 2 Tables: Regions, Grades, Matrix Reporting, Closure, Currency, FiscalCalendar
-- ===========================================================================
IF OBJECT_ID(N'dbo.Region', N'U') IS NULL
CREATE TABLE [dbo].[Region] (
    [RegionId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_Region] PRIMARY KEY,
    [RegionCode] NVARCHAR(20) NOT NULL,
    [RegionName] NVARCHAR(200) NOT NULL,
    [ParentRegionId] UNIQUEIDENTIFIER NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_Region_IsActive] DEFAULT 1,
    [ValidFrom] DATE NOT NULL CONSTRAINT [DF_Region_ValidFrom] DEFAULT CONVERT(DATE, SYSUTCDATETIME()),
    [ValidTo] DATE NULL,
    [ArchivedAtUtc] DATETIMEOFFSET NULL,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.JobGrade', N'U') IS NULL
CREATE TABLE [dbo].[JobGrade] (
    [JobGradeId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_JobGrade] PRIMARY KEY,
    [JobGradeCode] NVARCHAR(20) NOT NULL,
    [JobGradeName] NVARCHAR(100) NOT NULL,
    [GradeLevel] INT NOT NULL,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_JobGrade_IsActive] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.EmployeeReportingLine', N'U') IS NULL
CREATE TABLE [dbo].[EmployeeReportingLine] (
    [ReportingLineId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_EmployeeReportingLine] PRIMARY KEY,
    [EmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [ManagerEmployeeId] UNIQUEIDENTIFIER NOT NULL,
    [RelationshipType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_ERL_RelType] DEFAULT N'Functional',
    [Weight] DECIMAL(5,2) NOT NULL CONSTRAINT [DF_ERL_Weight] DEFAULT 100,
    [ValidFrom] DATE NOT NULL CONSTRAINT [DF_ERL_ValidFrom] DEFAULT CONVERT(DATE, SYSUTCDATETIME()),
    [ValidTo] DATE NULL,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_ERL_IsActive] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [CK_ERL_NoSelf_v4] CHECK ([EmployeeId] <> [ManagerEmployeeId])
);

IF OBJECT_ID(N'dbo.OrgClosureNode', N'U') IS NULL
CREATE TABLE [dbo].[OrgClosureNode] (
    [ClosureId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_OrgClosureNode] PRIMARY KEY,
    [AncestorUnitId] UNIQUEIDENTIFIER NOT NULL,
    [DescendantUnitId] UNIQUEIDENTIFIER NOT NULL,
    [Depth] INT NOT NULL,
    [RebuiltAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_OCN_Rebuilt] DEFAULT SYSUTCDATETIME(),
    CONSTRAINT [CK_OCN_Depth] CHECK ([Depth] >= 0)
);

IF OBJECT_ID(N'dbo.Currency', N'U') IS NULL
CREATE TABLE [dbo].[Currency] (
    [CurrencyId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_Currency] PRIMARY KEY,
    [CurrencyCode] CHAR(3) NOT NULL,
    [CurrencyName] NVARCHAR(100) NOT NULL,
    [Symbol] NVARCHAR(10) NULL,
    [IsBaseCurrency] BIT NOT NULL CONSTRAINT [DF_Currency_Base] DEFAULT 0,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_Currency_Active] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.FiscalCalendar', N'U') IS NULL
CREATE TABLE [dbo].[FiscalCalendar] (
    [FiscalCalendarId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_FiscalCalendar] PRIMARY KEY,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [CalendarName] NVARCHAR(100) NOT NULL,
    [CalendarType] NVARCHAR(20) NOT NULL CONSTRAINT [DF_FC_CalType] DEFAULT N'GC',
    [FiscalYearStartMonth] INT NOT NULL CONSTRAINT [DF_FC_StartMonth] DEFAULT 1,
    [IsDefault] BIT NOT NULL CONSTRAINT [DF_FC_IsDefault] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL,
    CONSTRAINT [CK_FC_StartMonth] CHECK ([FiscalYearStartMonth] BETWEEN 1 AND 12)
);

-- ===========================================================================
-- 3. Section 3 & 3b Tables: StrategyMapVersion, ScoreCalculationRun, ScorecardLine, Scorecard, Comment, WeightingRule, ScoringBand
-- ===========================================================================
IF OBJECT_ID(N'dbo.StrategyMapVersion', N'U') IS NULL
CREATE TABLE [dbo].[StrategyMapVersion] (
    [StrategyMapVersionId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_StrategyMapVersion] PRIMARY KEY,
    [CycleId] UNIQUEIDENTIFIER NULL,
    [VersionName] NVARCHAR(100) NOT NULL,
    [VersionNumber] INT NOT NULL CONSTRAINT [DF_SMV_Num] DEFAULT 1,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [LayoutJson] NVARCHAR(MAX) NULL,
    [EffectiveFrom] DATE NOT NULL,
    [EffectiveTo] DATE NULL,
    [CreatedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_SMV_Created] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.ScoreCalculationRun', N'U') IS NULL
CREATE TABLE [dbo].[ScoreCalculationRun] (
    [ScoreCalculationRunId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ScoreCalculationRun] PRIMARY KEY,
    [RunCode] NVARCHAR(40) NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NULL,
    [LegalEntityId] UNIQUEIDENTIFIER NULL,
    [CalculationVersion] INT NOT NULL CONSTRAINT [DF_SCR_Ver] DEFAULT 1,
    [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_SCR_Status] DEFAULT N'Pending',
    [LinesGenerated] INT NOT NULL CONSTRAINT [DF_SCR_Lines] DEFAULT 0,
    [StartedAtUtc] DATETIMEOFFSET NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [ErrorMessage] NVARCHAR(2000) NULL,
    [TriggeredBy] NVARCHAR(256) NULL,
    [IsFinal] BIT NOT NULL CONSTRAINT [DF_SCR_Final] DEFAULT 0,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_SCR_Created] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.Scorecard', N'U') IS NULL
CREATE TABLE [dbo].[Scorecard] (
    [ScorecardId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_Scorecard] PRIMARY KEY,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_SC_Status] DEFAULT N'Draft',
    [PerspectiveWeightsJson] NVARCHAR(MAX) NULL,
    [OverallScore] DECIMAL(9,4) NULL,
    [OverallRAG] NVARCHAR(10) NULL,
    [LastCalculationRunId] UNIQUEIDENTIFIER NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_SC_Created] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.ScorecardLine', N'U') IS NULL
CREATE TABLE [dbo].[ScorecardLine] (
    [ScorecardLineId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ScorecardLine] PRIMARY KEY,
    [ScoreCalculationRunId] UNIQUEIDENTIFIER NOT NULL,
    [ScorecardId] UNIQUEIDENTIFIER NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NOT NULL,
    [PerspectiveId] UNIQUEIDENTIFIER NULL,
    [ObjectiveId] UNIQUEIDENTIFIER NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [LineType] NVARCHAR(20) NOT NULL,
    [RawScore] DECIMAL(9,4) NULL,
    [WeightedScore] DECIMAL(9,4) NULL,
    [Weight] DECIMAL(5,2) NULL,
    [AchievementPct] DECIMAL(9,4) NULL,
    [RAGStatus] NVARCHAR(10) NULL,
    [CalculatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_SCL_Calc] DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.ScorecardComment', N'U') IS NULL
CREATE TABLE [dbo].[ScorecardComment] (
    [CommentId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ScorecardComment] PRIMARY KEY,
    [ScorecardId] UNIQUEIDENTIFIER NOT NULL,
    [PerspectiveId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [CommentText] NVARCHAR(4000) NOT NULL,
    [AuthorEmployeeId] UNIQUEIDENTIFIER NULL,
    [AuthorUserId] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_SCM_Created] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.WeightingRule', N'U') IS NULL
CREATE TABLE [dbo].[WeightingRule] (
    [WeightingRuleId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_WeightingRule] PRIMARY KEY,
    [ScopeType] NVARCHAR(30) NOT NULL,
    [ScopeId] UNIQUEIDENTIFIER NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [Weight] DECIMAL(5,2) NOT NULL,
    [ValidFrom] DATE NOT NULL CONSTRAINT [DF_WR_ValidFrom] DEFAULT CONVERT(DATE, SYSUTCDATETIME()),
    [ValidTo] DATE NULL,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.ScoringBand', N'U') IS NULL
CREATE TABLE [dbo].[ScoringBand] (
    [ScoringBandId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ScoringBand] PRIMARY KEY,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [BandName] NVARCHAR(60) NOT NULL CONSTRAINT [DF_SB_Name] DEFAULT N'Band',
    [MinValue] DECIMAL(18,4) NOT NULL,
    [MaxValue] DECIMAL(18,4) NOT NULL,
    [Score] DECIMAL(5,2) NOT NULL,
    [ColorCode] NVARCHAR(20) NOT NULL,
    [RagCode] NVARCHAR(10) NOT NULL CONSTRAINT [DF_SB_Rag] DEFAULT N'Amber',
    [RowVersion] ROWVERSION NOT NULL
);

-- ===========================================================================
-- 4. Section 4 Tables: CascadeMap, CascadeAllocationRule, CascadeRun, CascadeRunStep, CascadeLineage
-- ===========================================================================
IF OBJECT_ID(N'dbo.CascadeMap', N'U') IS NULL
CREATE TABLE [dbo].[CascadeMap] (
    [CascadeMapId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_CascadeMap] PRIMARY KEY,
    [SourceKpiId] UNIQUEIDENTIFIER NOT NULL,
    [TargetKpiId] UNIQUEIDENTIFIER NOT NULL,
    [CascadeType] NVARCHAR(30) NOT NULL,
    [AllocationMethod] NVARCHAR(30) NULL,
    [FormulaExpression] NVARCHAR(2000) NULL,
    [PreserveManualAdjustments] BIT NOT NULL CONSTRAINT [DF_CM_Preserve] DEFAULT 1,
    [ValidFrom] DATE NOT NULL CONSTRAINT [DF_CM_ValidFrom] DEFAULT CONVERT(DATE, SYSUTCDATETIME()),
    [ValidTo] DATE NULL,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_CM_IsActive] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.CascadeAllocationRule', N'U') IS NULL
CREATE TABLE [dbo].[CascadeAllocationRule] (
    [AllocationRuleId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_CascadeAllocationRule] PRIMARY KEY,
    [CascadeMapId] UNIQUEIDENTIFIER NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NOT NULL,
    [FactorValue] DECIMAL(18,6) NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_CAR_Active] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.CascadeRun', N'U') IS NULL
CREATE TABLE [dbo].[CascadeRun] (
    [CascadeRunId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_CascadeRun] PRIMARY KEY,
    [RunCode] NVARCHAR(40) NOT NULL,
    [CycleId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_CR_Status] DEFAULT N'Pending',
    [StepsSucceeded] INT NOT NULL CONSTRAINT [DF_CR_StepsOk] DEFAULT 0,
    [StepsSkipped] INT NOT NULL CONSTRAINT [DF_CR_StepsSkip] DEFAULT 0,
    [StartedAtUtc] DATETIMEOFFSET NULL,
    [CompletedAtUtc] DATETIMEOFFSET NULL,
    [ErrorMessage] NVARCHAR(2000) NULL,
    [TriggeredBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_CR_Created] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.CascadeRunStep', N'U') IS NULL
CREATE TABLE [dbo].[CascadeRunStep] (
    [CascadeRunStepId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_CascadeRunStep] PRIMARY KEY,
    [CascadeRunId] UNIQUEIDENTIFIER NOT NULL,
    [CascadeMapId] UNIQUEIDENTIFIER NOT NULL,
    [StepOrder] INT NOT NULL,
    [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_CRS_Status] DEFAULT N'Pending',
    [ErrorMessage] NVARCHAR(2000) NULL,
    [ProcessedAtUtc] DATETIMEOFFSET NULL
);

IF OBJECT_ID(N'dbo.CascadeLineage', N'U') IS NULL
CREATE TABLE [dbo].[CascadeLineage] (
    [CascadeLineageId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_CascadeLineage] PRIMARY KEY,
    [CascadeRunId] UNIQUEIDENTIFIER NULL,
    [ParentKpiId] UNIQUEIDENTIFIER NOT NULL,
    [ChildKpiId] UNIQUEIDENTIFIER NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [ComputedValue] DECIMAL(18,4) NOT NULL,
    [CascadeType] NVARCHAR(30) NULL,
    [ComputedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_CL_Computed] DEFAULT SYSUTCDATETIME()
);

-- ===========================================================================
-- 5. Section 5 & 6 Tables: Data Quality, Peer Groups, Benchmarking, Initiative Progress
-- ===========================================================================
IF OBJECT_ID(N'dbo.ValidationRule', N'U') IS NULL
CREATE TABLE [dbo].[ValidationRule] (
    [ValidationRuleId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ValidationRule] PRIMARY KEY,
    [RuleCode] NVARCHAR(40) NOT NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [RuleType] NVARCHAR(30) NOT NULL,
    [Expression] NVARCHAR(2000) NOT NULL,
    [Severity] NVARCHAR(20) NOT NULL CONSTRAINT [DF_VR_Sev] DEFAULT N'Error',
    [IsActive] BIT NOT NULL CONSTRAINT [DF_VR_Active] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.DataLoadBatch', N'U') IS NULL
CREATE TABLE [dbo].[DataLoadBatch] (
    [DataLoadBatchId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_DataLoadBatch] PRIMARY KEY,
    [BatchCode] NVARCHAR(40) NOT NULL,
    [SourceSystem] NVARCHAR(50) NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NULL,
    [LoadedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_DLB_Loaded] DEFAULT SYSUTCDATETIME(),
    [LoadedBy] NVARCHAR(256) NULL,
    [RowCount] INT NOT NULL CONSTRAINT [DF_DLB_Rows] DEFAULT 0,
    [ErrorCount] INT NOT NULL CONSTRAINT [DF_DLB_Errs] DEFAULT 0,
    [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_DLB_Status] DEFAULT N'Pending',
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.ValidationResult', N'U') IS NULL
CREATE TABLE [dbo].[ValidationResult] (
    [ValidationResultId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ValidationResult] PRIMARY KEY,
    [ValidationRuleId] UNIQUEIDENTIFIER NOT NULL,
    [DataLoadBatchId] UNIQUEIDENTIFIER NULL,
    [ActualId] UNIQUEIDENTIFIER NULL,
    [KpiId] UNIQUEIDENTIFIER NULL,
    [Severity] NVARCHAR(20) NOT NULL,
    [ErrorDescription] NVARCHAR(2000) NOT NULL,
    [ResolutionStatus] NVARCHAR(20) NOT NULL CONSTRAINT [DF_VRes_Status] DEFAULT N'Open',
    [ResolutionNote] NVARCHAR(1000) NULL,
    [ResolvedAtUtc] DATETIMEOFFSET NULL,
    [ResolvedBy] NVARCHAR(256) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_VRes_Created] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.InitiativeProgress', N'U') IS NULL
CREATE TABLE [dbo].[InitiativeProgress] (
    [InitiativeProgressId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_InitiativeProgress] PRIMARY KEY,
    [InitiativeId] UNIQUEIDENTIFIER NOT NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [ProgressPct] DECIMAL(5,2) NOT NULL,
    [Comments] NVARCHAR(2000) NULL,
    [ReportedBy] NVARCHAR(256) NULL,
    [ReportedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_IP_Rep] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.PeerGroup', N'U') IS NULL
CREATE TABLE [dbo].[PeerGroup] (
    [PeerGroupId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_PeerGroup] PRIMARY KEY,
    [PeerGroupCode] NVARCHAR(30) NOT NULL,
    [PeerGroupName] NVARCHAR(200) NOT NULL,
    [Description] NVARCHAR(500) NULL,
    [IsActive] BIT NOT NULL CONSTRAINT [DF_PG_Active] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.PeerGroupMember', N'U') IS NULL
CREATE TABLE [dbo].[PeerGroupMember] (
    [PeerGroupMemberId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_PeerGroupMember] PRIMARY KEY,
    [PeerGroupId] UNIQUEIDENTIFIER NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NOT NULL,
    [JoinedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_PGM_Joined] DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.Benchmark', N'U') IS NULL
CREATE TABLE [dbo].[Benchmark] (
    [BenchmarkId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_Benchmark] PRIMARY KEY,
    [KpiId] UNIQUEIDENTIFIER NOT NULL,
    [PeerGroupId] UNIQUEIDENTIFIER NULL,
    [PeriodId] UNIQUEIDENTIFIER NOT NULL,
    [BenchmarkValue] DECIMAL(18,4) NOT NULL,
    [Source] NVARCHAR(100) NULL,
    [Percentile] DECIMAL(5,2) NULL,
    [ComparisonType] NVARCHAR(30) NULL,
    [RowVersion] ROWVERSION NOT NULL
);

-- ===========================================================================
-- 6. Section 7..10 Tables: Security Grants, Alerts, Translations, Approvals
-- ===========================================================================
IF OBJECT_ID(N'dbo.UserOrgAccess', N'U') IS NULL
CREATE TABLE [dbo].[UserOrgAccess] (
    [UserOrgAccessId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_UserOrgAccess] PRIMARY KEY,
    [UserId] NVARCHAR(450) NOT NULL,
    [OrgUnitId] UNIQUEIDENTIFIER NOT NULL,
    [AccessLevel] NVARCHAR(20) NOT NULL CONSTRAINT [DF_UOA_Lvl] DEFAULT N'Read',
    [GrantedBy] NVARCHAR(256) NULL,
    [GrantedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_UOA_Granted] DEFAULT SYSUTCDATETIME(),
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.ApprovalRecord', N'U') IS NULL
CREATE TABLE [dbo].[ApprovalRecord] (
    [ApprovalId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_ApprovalRecord] PRIMARY KEY,
    [WorkflowInstanceId] UNIQUEIDENTIFIER NOT NULL,
    [ApproverUserId] NVARCHAR(450) NOT NULL,
    [Decision] NVARCHAR(20) NOT NULL,
    [Comment] NVARCHAR(2000) NULL,
    [DecidedAtUtc] DATETIMEOFFSET NOT NULL CONSTRAINT [DF_ARec_Dec] DEFAULT SYSUTCDATETIME()
);

IF OBJECT_ID(N'dbo.AlertRule', N'U') IS NULL
CREATE TABLE [dbo].[AlertRule] (
    [AlertRuleId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_AlertRule] PRIMARY KEY,
    [RuleName] NVARCHAR(200) NOT NULL,
    [EntityType] NVARCHAR(50) NOT NULL,
    [ConditionExpression] NVARCHAR(2000) NOT NULL,
    [Severity] NVARCHAR(20) NOT NULL CONSTRAINT [DF_AR_Sev] DEFAULT N'Warning',
    [IsActive] BIT NOT NULL CONSTRAINT [DF_AR_Active] DEFAULT 1,
    [RowVersion] ROWVERSION NOT NULL
);

IF OBJECT_ID(N'dbo.Translation', N'U') IS NULL
CREATE TABLE [dbo].[Translation] (
    [TranslationId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_Translation] PRIMARY KEY,
    [EntityType] NVARCHAR(50) NOT NULL,
    [EntityId] UNIQUEIDENTIFIER NOT NULL,
    [LanguageCode] CHAR(5) NOT NULL,
    [FieldName] NVARCHAR(100) NOT NULL,
    [TranslatedText] NVARCHAR(MAX) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL
);

-- ===========================================================================
-- 7. Indexes, Cycle Prevention Trigger, RLS Predicate & Reporting Views
-- ===========================================================================
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_OrgClosureNode_Pair' AND object_id = OBJECT_ID(N'dbo.OrgClosureNode'))
    CREATE UNIQUE INDEX [UX_OrgClosureNode_Pair] ON [dbo].[OrgClosureNode]([AncestorUnitId], [DescendantUnitId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgClosureNode_Descendant' AND object_id = OBJECT_ID(N'dbo.OrgClosureNode'))
    CREATE INDEX [IX_OrgClosureNode_Descendant] ON [dbo].[OrgClosureNode]([DescendantUnitId], [Depth]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Currency_Code' AND object_id = OBJECT_ID(N'dbo.Currency'))
    CREATE UNIQUE INDEX [UX_Currency_Code] ON [dbo].[Currency]([CurrencyCode]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Region_Code' AND object_id = OBJECT_ID(N'dbo.Region'))
    CREATE UNIQUE INDEX [UX_Region_Code] ON [dbo].[Region]([RegionCode]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_CascadeMap_Pair' AND object_id = OBJECT_ID(N'dbo.CascadeMap'))
    CREATE UNIQUE INDEX [UX_CascadeMap_Pair] ON [dbo].[CascadeMap]([SourceKpiId], [TargetKpiId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ScoreCalculationRun_Code' AND object_id = OBJECT_ID(N'dbo.ScoreCalculationRun'))
    CREATE UNIQUE INDEX [UX_ScoreCalculationRun_Code] ON [dbo].[ScoreCalculationRun]([RunCode]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_CascadeRun_Code' AND object_id = OBJECT_ID(N'dbo.CascadeRun'))
    CREATE UNIQUE INDEX [UX_CascadeRun_Code] ON [dbo].[CascadeRun]([RunCode]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardLine_Run' AND object_id = OBJECT_ID(N'dbo.ScorecardLine'))
    CREATE INDEX [IX_ScorecardLine_Run] ON [dbo].[ScorecardLine]([ScoreCalculationRunId], [LineType]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardLine_Unit' AND object_id = OBJECT_ID(N'dbo.ScorecardLine'))
    CREATE INDEX [IX_ScorecardLine_Unit] ON [dbo].[ScorecardLine]([OrgUnitId], [LineType]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CascadeLineage_Run' AND object_id = OBJECT_ID(N'dbo.CascadeLineage'))
    CREATE INDEX [IX_CascadeLineage_Run] ON [dbo].[CascadeLineage]([CascadeRunId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CascadeLineage_KpiPeriod' AND object_id = OBJECT_ID(N'dbo.CascadeLineage'))
    CREATE INDEX [IX_CascadeLineage_KpiPeriod] ON [dbo].[CascadeLineage]([ChildKpiId], [PeriodId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PeerGroupMember_Pair' AND object_id = OBJECT_ID(N'dbo.PeerGroupMember'))
    CREATE UNIQUE INDEX [UX_PeerGroupMember_Pair] ON [dbo].[PeerGroupMember]([PeerGroupId], [OrgUnitId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_UserOrgAccess_Pair' AND object_id = OBJECT_ID(N'dbo.UserOrgAccess'))
    CREATE UNIQUE INDEX [UX_UserOrgAccess_Pair] ON [dbo].[UserOrgAccess]([UserId], [OrgUnitId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Translation_Key' AND object_id = OBJECT_ID(N'dbo.Translation'))
    CREATE UNIQUE INDEX [UX_Translation_Key] ON [dbo].[Translation]([EntityType], [EntityId], [LanguageCode], [FieldName]);

IF OBJECT_ID(N'dbo.trg_CascadeMap_PreventCycle', N'TR') IS NOT NULL
    DROP TRIGGER [dbo].[trg_CascadeMap_PreventCycle];
EXEC(N'
CREATE TRIGGER [dbo].[trg_CascadeMap_PreventCycle]
ON [dbo].[CascadeMap]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1 FROM inserted WHERE [SourceKpiId] = [TargetKpiId]
    )
    BEGIN
        RAISERROR(N''CascadeMap cannot self-link a KPI.'', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    IF EXISTS (
        WITH Reach AS (
            SELECT i.[SourceKpiId] AS Src, i.[TargetKpiId] AS Tgt
            FROM inserted i
            UNION ALL
            SELECT r.Src, c.[TargetKpiId]
            FROM Reach r
            INNER JOIN [dbo].[CascadeMap] c ON c.[SourceKpiId] = r.Tgt
        )
        SELECT 1 FROM Reach WHERE Src = Tgt
    )
    BEGIN
        RAISERROR(N''CascadeMap would create a cycle.'', 16, 1);
        ROLLBACK TRANSACTION;
    END;
END;
');

IF OBJECT_ID(N'sec.fn_TenantAccessPredicate_v4', N'IF') IS NOT NULL
    DROP FUNCTION [sec].[fn_TenantAccessPredicate_v4];
EXEC(N'
CREATE FUNCTION [sec].[fn_TenantAccessPredicate_v4](@OrgUnitId UNIQUEIDENTIFIER)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT 1 AS fn_result
    WHERE EXISTS (
        SELECT 1
        FROM [dbo].[UserOrgAccess] uoa
        INNER JOIN [dbo].[OrgClosureNode] ocn ON ocn.[AncestorUnitId] = uoa.[OrgUnitId]
        WHERE uoa.[UserId] = CAST(SESSION_CONTEXT(N''UserId'') AS NVARCHAR(450))
          AND ocn.[DescendantUnitId] = @OrgUnitId
    )
    OR CAST(SESSION_CONTEXT(N''IsSystemAdmin'') AS BIT) = 1;
');

IF OBJECT_ID(N'rpt.vw_ScorecardFact', N'V') IS NOT NULL
    DROP VIEW [rpt].[vw_ScorecardFact];
EXEC(N'
CREATE VIEW [rpt].[vw_ScorecardFact] AS
SELECT
    sc.[ScorecardId],
    sc.[OrgUnitId],
    ou.[UnitCode] AS [OrgUnitCode],
    ou.[NameEn] AS [OrgUnitName],
    sc.[PeriodId],
    fp.[PeriodCode],
    fp.[PeriodType],
    persp.[PerspectiveId],
    persp.[NameEn] AS [PerspectiveName],
    o.[ObjectiveId],
    o.[TitleEn] AS [ObjectiveName],
    k.[KpiId],
    k.[KpiCode],
    k.[NameEn] AS [KpiName],
    COALESCE(pa.[TargetValue], k.[AnnualTargetValue]) AS [TargetValue],
    pa.[RawActualValue] AS [ActualValue],
    pa.[Variance],
    pa.[AchievementPct],
    pa.[RAGStatus],
    k.[WeightPct] AS [Weight],
    sc.[OverallScore],
    sc.[OverallRAG]
FROM [dbo].[Scorecard] sc
INNER JOIN [dbo].[OrganizationalUnit] ou ON ou.[UnitId] = sc.[OrgUnitId]
INNER JOIN [dbo].[FiscalPeriod] fp ON fp.[PeriodId] = sc.[PeriodId]
INNER JOIN [dbo].[StrategicObjective] o ON o.[CycleId] = sc.[CycleId]
INNER JOIN [dbo].[Perspective] persp ON persp.[PerspectiveId] = o.[PerspectiveId]
INNER JOIN [dbo].[KPI] k ON k.[ObjectiveId] = o.[ObjectiveId]
LEFT JOIN [dbo].[PerformanceActual] pa
       ON pa.[KpiId] = k.[KpiId] AND pa.[PeriodId] = sc.[PeriodId] AND pa.[SubjectId] = sc.[OrgUnitId];
');

IF OBJECT_ID(N'rpt.vw_StrategyMap', N'V') IS NOT NULL
    DROP VIEW [rpt].[vw_StrategyMap];
EXEC(N'
CREATE VIEW [rpt].[vw_StrategyMap] AS
SELECT
    o.[ObjectiveId],
    o.[CycleId],
    o.[ObjectiveCode],
    o.[TitleEn] AS [ObjectiveName],
    o.[PerspectiveId],
    ol.[LinkId] AS [ObjectiveLinkId],
    ol.[ChildObjectiveId] AS [LinkedObjectiveId],
    ol.[CascadeMode] AS [LinkType],
    ol.[ContributionWeightPct] AS [Weight],
    ol.[PosX],
    ol.[PosY],
    ol.[LayoutVersion]
FROM [dbo].[StrategicObjective] o
LEFT JOIN [dbo].[ObjectiveCascadingLink] ol ON ol.[ParentObjectiveId] = o.[ObjectiveId];
');
