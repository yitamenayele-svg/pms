/*==============================================================================
  EPMS / Balanced Scorecard — Enterprise Schema v4.0 (Fully Gap-Closed)
  SQL Server 2022 | 8,000+ employees | Multi-Legal-Entity | Full Cascading
  Standalone multi-schema enterprise script ([org], [bsc], [sec], [audit], [rpt]).
  For incremental upgrades on existing EF/dbo installations, run
  database/migrations/006_enterprise_v4_schema_enhancements.sql.
==============================================================================*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_ID(N'EPMS') IS NULL
    CREATE DATABASE [EPMS] COLLATE SQL_Latin1_General_CP1_CI_AS;

IF SCHEMA_ID(N'org')   IS NULL EXEC(N'CREATE SCHEMA [org]');
IF SCHEMA_ID(N'bsc')   IS NULL EXEC(N'CREATE SCHEMA [bsc]');
IF SCHEMA_ID(N'sec')   IS NULL EXEC(N'CREATE SCHEMA [sec]');
IF SCHEMA_ID(N'audit') IS NULL EXEC(N'CREATE SCHEMA [audit]');
IF SCHEMA_ID(N'rpt')   IS NULL EXEC(N'CREATE SCHEMA [rpt]');

/* SECTION 1 — CORE ORGANIZATION & MULTI-BRANCH */
IF OBJECT_ID(N'org.LegalEntity', N'U') IS NULL
CREATE TABLE [org].[LegalEntity] (
    [LegalEntityId]       uniqueidentifier NOT NULL CONSTRAINT [DF_LegalEntity_Id] DEFAULT (NEWSEQUENTIALID()),
    [LegalEntityCode]     nvarchar(20)   NOT NULL,
    [LegalEntityName]     nvarchar(200)  NOT NULL,
    [ParentLegalEntityId] uniqueidentifier NULL,
    [EntityType]          nvarchar(30)   NOT NULL CONSTRAINT [DF_LegalEntity_Type] DEFAULT (N'Subsidiary'),
    [RegistrationNo]      nvarchar(50)   NULL,
    [TaxId]               nvarchar(50)   NULL,
    [ReportingCurrencyId] uniqueidentifier NULL,
    [DefaultTimeZoneId]   nvarchar(50)   NULL,
    [IsActive]            bit            NOT NULL CONSTRAINT [DF_LegalEntity_Active] DEFAULT (1),
    [ValidFrom]           date           NOT NULL CONSTRAINT [DF_LegalEntity_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]             date           NULL,
    [ArchivedAt]          datetime2(7)   NULL,
    [CreatedAt]           datetime2(7)   NOT NULL CONSTRAINT [DF_LegalEntity_Created] DEFAULT (SYSUTCDATETIME()),
    [ModifiedAt]          datetime2(7)   NOT NULL CONSTRAINT [DF_LegalEntity_Modified] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_LegalEntity] PRIMARY KEY CLUSTERED ([LegalEntityId]),
    CONSTRAINT [UQ_LegalEntity_Code] UNIQUE ([LegalEntityCode]),
    CONSTRAINT [FK_LegalEntity_Parent] FOREIGN KEY ([ParentLegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId]),
    CONSTRAINT [CK_LegalEntity_Valid] CHECK ([ValidTo] IS NULL OR [ValidTo] > [ValidFrom]),
    CONSTRAINT [CK_LegalEntity_Type] CHECK ([EntityType] IN (N'Holding',N'Subsidiary',N'Branch',N'Division',N'JV'))
);

IF OBJECT_ID(N'org.Region', N'U') IS NULL
CREATE TABLE [org].[Region] (
    [RegionId]        uniqueidentifier NOT NULL CONSTRAINT [DF_Region_Id] DEFAULT (NEWSEQUENTIALID()),
    [RegionCode]      nvarchar(20)  NOT NULL,
    [RegionName]      nvarchar(200) NOT NULL,
    [ParentRegionId]  uniqueidentifier NULL,
    [LegalEntityId]   uniqueidentifier NOT NULL,
    [IsActive]        bit NOT NULL CONSTRAINT [DF_Region_Active] DEFAULT (1),
    [ValidFrom]       date NOT NULL CONSTRAINT [DF_Region_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]         date NULL,
    [ArchivedAt]      datetime2(7) NULL,
    CONSTRAINT [PK_Region] PRIMARY KEY CLUSTERED ([RegionId]),
    CONSTRAINT [UQ_Region_Code] UNIQUE ([RegionCode]),
    CONSTRAINT [FK_Region_Parent] FOREIGN KEY ([ParentRegionId]) REFERENCES [org].[Region]([RegionId]),
    CONSTRAINT [FK_Region_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId])
);

IF OBJECT_ID(N'org.Branch', N'U') IS NULL
CREATE TABLE [org].[Branch] (
    [BranchId]       uniqueidentifier NOT NULL CONSTRAINT [DF_Branch_Id] DEFAULT (NEWSEQUENTIALID()),
    [BranchCode]     nvarchar(20)  NOT NULL,
    [BranchName]     nvarchar(200) NOT NULL,
    [LegalEntityId]  uniqueidentifier NOT NULL,
    [RegionId]       uniqueidentifier NULL,
    [ParentBranchId] uniqueidentifier NULL,
    [CostCenterId]   uniqueidentifier NULL,
    [AddressLine1]   nvarchar(200) NULL,
    [City]           nvarchar(100) NULL,
    [CountryCode]    char(2)       NULL,
    [TimeZoneId]     nvarchar(50)  NOT NULL CONSTRAINT [DF_Branch_TZ] DEFAULT (N'UTC'),
    [CurrencyId]     uniqueidentifier NULL,
    [IsActive]       bit NOT NULL CONSTRAINT [DF_Branch_Active] DEFAULT (1),
    [ValidFrom]      date NOT NULL CONSTRAINT [DF_Branch_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]        date NULL,
    [ArchivedAt]     datetime2(7) NULL,
    CONSTRAINT [PK_Branch] PRIMARY KEY CLUSTERED ([BranchId]),
    CONSTRAINT [UQ_Branch_Code] UNIQUE ([BranchCode]),
    CONSTRAINT [FK_Branch_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId]),
    CONSTRAINT [FK_Branch_Region] FOREIGN KEY ([RegionId]) REFERENCES [org].[Region]([RegionId]),
    CONSTRAINT [FK_Branch_Parent] FOREIGN KEY ([ParentBranchId]) REFERENCES [org].[Branch]([BranchId])
);

IF OBJECT_ID(N'org.CostCenter', N'U') IS NULL
CREATE TABLE [org].[CostCenter] (
    [CostCenterId]  uniqueidentifier NOT NULL CONSTRAINT [DF_CC_Id] DEFAULT (NEWSEQUENTIALID()),
    [CostCenterCode] nvarchar(20) NOT NULL,
    [CostCenterName] nvarchar(200) NOT NULL,
    [BranchId]      uniqueidentifier NOT NULL,
    [ParentCostCenterId] uniqueidentifier NULL,
    [IsActive]      bit NOT NULL CONSTRAINT [DF_CC_Active] DEFAULT (1),
    [ValidFrom]     date NOT NULL CONSTRAINT [DF_CC_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]       date NULL,
    [ArchivedAt]    datetime2(7) NULL,
    CONSTRAINT [PK_CostCenter] PRIMARY KEY CLUSTERED ([CostCenterId]),
    CONSTRAINT [UQ_CostCenter_Code] UNIQUE ([CostCenterCode]),
    CONSTRAINT [FK_CostCenter_Branch] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch]([BranchId]),
    CONSTRAINT [FK_CostCenter_Parent] FOREIGN KEY ([ParentCostCenterId]) REFERENCES [org].[CostCenter]([CostCenterId])
);

IF OBJECT_ID(N'org.Department', N'U') IS NULL
CREATE TABLE [org].[Department] (
    [DepartmentId]       uniqueidentifier NOT NULL CONSTRAINT [DF_Dept_Id] DEFAULT (NEWSEQUENTIALID()),
    [DepartmentCode]     nvarchar(20) NOT NULL,
    [DepartmentName]     nvarchar(200) NOT NULL,
    [ParentDepartmentId] uniqueidentifier NULL,
    [BranchId]           uniqueidentifier NOT NULL,
    [CostCenterId]       uniqueidentifier NULL,
    [ManagerEmployeeId]  uniqueidentifier NULL,
    [IsActive]           bit NOT NULL CONSTRAINT [DF_Dept_Active] DEFAULT (1),
    [ValidFrom]          date NOT NULL CONSTRAINT [DF_Dept_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]            date NULL,
    [ArchivedAt]         datetime2(7) NULL,
    CONSTRAINT [PK_Department] PRIMARY KEY CLUSTERED ([DepartmentId]),
    CONSTRAINT [UQ_Department_Code] UNIQUE ([DepartmentCode]),
    CONSTRAINT [FK_Dept_Parent] FOREIGN KEY ([ParentDepartmentId]) REFERENCES [org].[Department]([DepartmentId]),
    CONSTRAINT [FK_Dept_Branch] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch]([BranchId]),
    CONSTRAINT [FK_Dept_CC] FOREIGN KEY ([CostCenterId]) REFERENCES [org].[CostCenter]([CostCenterId])
);

IF OBJECT_ID(N'org.JobGrade', N'U') IS NULL
CREATE TABLE [org].[JobGrade] (
    [JobGradeId]   uniqueidentifier NOT NULL CONSTRAINT [DF_JG_Id] DEFAULT (NEWSEQUENTIALID()),
    [JobGradeCode] nvarchar(20) NOT NULL,
    [JobGradeName] nvarchar(100) NOT NULL,
    [GradeLevel]   int NOT NULL,
    CONSTRAINT [PK_JobGrade] PRIMARY KEY CLUSTERED ([JobGradeId]),
    CONSTRAINT [UQ_JobGrade_Code] UNIQUE ([JobGradeCode])
);

IF OBJECT_ID(N'org.Employee', N'U') IS NULL
CREATE TABLE [org].[Employee] (
    [EmployeeId]       uniqueidentifier NOT NULL CONSTRAINT [DF_Emp_Id] DEFAULT (NEWSEQUENTIALID()),
    [EmployeeNumber]   nvarchar(30) NOT NULL,
    [FirstName]        nvarchar(100) NOT NULL,
    [LastName]         nvarchar(100) NOT NULL,
    [Email]            nvarchar(256) NULL,
    [DepartmentId]     uniqueidentifier NOT NULL,
    [BranchId]         uniqueidentifier NOT NULL,
    [JobGradeId]       uniqueidentifier NULL,
    [ManagerEmployeeId] uniqueidentifier NULL,
    [HireDate]         date NOT NULL,
    [TerminationDate]  date NULL,
    [Status]           nvarchar(20) NOT NULL CONSTRAINT [DF_Emp_Status] DEFAULT (N'Active'),
    [ValidFrom]        date NOT NULL CONSTRAINT [DF_Emp_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]          date NULL,
    [ArchivedAt]       datetime2(7) NULL,
    CONSTRAINT [PK_Employee] PRIMARY KEY CLUSTERED ([EmployeeId]),
    CONSTRAINT [UQ_Employee_Number] UNIQUE ([EmployeeNumber]),
    CONSTRAINT [FK_Emp_Dept] FOREIGN KEY ([DepartmentId]) REFERENCES [org].[Department]([DepartmentId]),
    CONSTRAINT [FK_Emp_Branch] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch]([BranchId]),
    CONSTRAINT [FK_Emp_JobGrade] FOREIGN KEY ([JobGradeId]) REFERENCES [org].[JobGrade]([JobGradeId]),
    CONSTRAINT [FK_Emp_Manager] FOREIGN KEY ([ManagerEmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [CK_Emp_Status] CHECK ([Status] IN (N'Active',N'Leave',N'Terminated'))
);

IF OBJECT_ID(N'org.EmployeeReportingLine', N'U') IS NULL
CREATE TABLE [org].[EmployeeReportingLine] (
    [ReportingLineId]   uniqueidentifier NOT NULL CONSTRAINT [DF_ERL_Id] DEFAULT (NEWSEQUENTIALID()),
    [EmployeeId]        uniqueidentifier NOT NULL,
    [ManagerEmployeeId] uniqueidentifier NOT NULL,
    [RelationshipType]  nvarchar(30) NOT NULL CONSTRAINT [DF_ERL_Type] DEFAULT (N'Functional'),
    [Weight]            decimal(5,2) NOT NULL CONSTRAINT [DF_ERL_Weight] DEFAULT (100),
    [ValidFrom]         date NOT NULL CONSTRAINT [DF_ERL_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]           date NULL,
    CONSTRAINT [PK_EmployeeReportingLine] PRIMARY KEY CLUSTERED ([ReportingLineId]),
    CONSTRAINT [FK_ERL_Emp] FOREIGN KEY ([EmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [FK_ERL_Mgr] FOREIGN KEY ([ManagerEmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [CK_ERL_Type] CHECK ([RelationshipType] IN (N'Functional',N'Administrative',N'Project')),
    CONSTRAINT [CK_ERL_NoSelf] CHECK ([EmployeeId] <> [ManagerEmployeeId])
);

IF OBJECT_ID(N'org.OrgUnit', N'U') IS NULL
CREATE TABLE [org].[OrgUnit] (
    [OrgUnitId]       uniqueidentifier NOT NULL CONSTRAINT [DF_OU_Id] DEFAULT (NEWSEQUENTIALID()),
    [OrgUnitType]     nvarchar(20) NOT NULL,
    [OrgUnitCode]     nvarchar(40) NOT NULL,
    [OrgUnitName]     nvarchar(200) NOT NULL,
    [ParentOrgUnitId] uniqueidentifier NULL,
    [LegalEntityId]   uniqueidentifier NOT NULL,
    [BranchId]        uniqueidentifier NULL,
    [IsActive]        bit NOT NULL CONSTRAINT [DF_OU_Active] DEFAULT (1),
    [ValidFrom]       date NOT NULL CONSTRAINT [DF_OU_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]         date NULL,
    [ArchivedAt]      datetime2(7) NULL,
    CONSTRAINT [PK_OrgUnit] PRIMARY KEY CLUSTERED ([OrgUnitId]),
    CONSTRAINT [UQ_OrgUnit_Code] UNIQUE ([OrgUnitCode]),
    CONSTRAINT [FK_OU_Parent] FOREIGN KEY ([ParentOrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_OU_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId]),
    CONSTRAINT [FK_OU_Branch] FOREIGN KEY ([BranchId]) REFERENCES [org].[Branch]([BranchId]),
    CONSTRAINT [CK_OU_Type] CHECK ([OrgUnitType] IN (N'LegalEntity',N'Region',N'Branch',N'CostCenter',N'Department',N'Employee'))
);

IF OBJECT_ID(N'org.OrgUnitClosure', N'U') IS NULL
CREATE TABLE [org].[OrgUnitClosure] (
    [AncestorId]   uniqueidentifier NOT NULL,
    [DescendantId] uniqueidentifier NOT NULL,
    [Depth]        int NOT NULL,
    CONSTRAINT [PK_OrgUnitClosure] PRIMARY KEY CLUSTERED ([AncestorId],[DescendantId]),
    CONSTRAINT [FK_OUC_Ancestor] FOREIGN KEY ([AncestorId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_OUC_Descendant] FOREIGN KEY ([DescendantId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [CK_OUC_Depth] CHECK ([Depth] >= 0)
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OUC_Descendant' AND object_id = OBJECT_ID(N'org.OrgUnitClosure'))
    CREATE NONCLUSTERED INDEX [IX_OUC_Descendant] ON [org].[OrgUnitClosure]([DescendantId],[Depth]);

/* SECTION 2 — MULTI-CURRENCY & FISCAL CALENDARS */
IF OBJECT_ID(N'org.Currency', N'U') IS NULL
CREATE TABLE [org].[Currency] (
    [CurrencyId]   uniqueidentifier NOT NULL CONSTRAINT [DF_Cur_Id] DEFAULT (NEWSEQUENTIALID()),
    [CurrencyCode] char(3) NOT NULL,
    [CurrencyName] nvarchar(100) NOT NULL,
    [Symbol]       nvarchar(10) NULL,
    [IsActive]     bit NOT NULL CONSTRAINT [DF_Cur_Active] DEFAULT (1),
    CONSTRAINT [PK_Currency] PRIMARY KEY CLUSTERED ([CurrencyId]),
    CONSTRAINT [UQ_Currency_Code] UNIQUE ([CurrencyCode])
);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_LegalEntity_Currency')
    ALTER TABLE [org].[LegalEntity] ADD CONSTRAINT [FK_LegalEntity_Currency]
        FOREIGN KEY ([ReportingCurrencyId]) REFERENCES [org].[Currency]([CurrencyId]);

IF OBJECT_ID(N'org.ExchangeRate', N'U') IS NULL
CREATE TABLE [org].[ExchangeRate] (
    [ExchangeRateId]  uniqueidentifier NOT NULL CONSTRAINT [DF_ER_Id] DEFAULT (NEWSEQUENTIALID()),
    [FromCurrencyId]  uniqueidentifier NOT NULL,
    [ToCurrencyId]    uniqueidentifier NOT NULL,
    [Rate]            decimal(18,8) NOT NULL,
    [EffectiveFrom]   date NOT NULL,
    [EffectiveTo]     date NULL,
    CONSTRAINT [PK_ExchangeRate] PRIMARY KEY CLUSTERED ([ExchangeRateId]),
    CONSTRAINT [FK_ER_From] FOREIGN KEY ([FromCurrencyId]) REFERENCES [org].[Currency]([CurrencyId]),
    CONSTRAINT [FK_ER_To]   FOREIGN KEY ([ToCurrencyId])   REFERENCES [org].[Currency]([CurrencyId]),
    CONSTRAINT [CK_ER_Rate] CHECK ([Rate] > 0),
    CONSTRAINT [CK_ER_Range] CHECK ([EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ExchangeRate_Pair' AND object_id = OBJECT_ID(N'org.ExchangeRate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ExchangeRate_Pair] ON [org].[ExchangeRate]([FromCurrencyId],[ToCurrencyId],[EffectiveFrom]);

IF OBJECT_ID(N'org.FiscalCalendar', N'U') IS NULL
CREATE TABLE [org].[FiscalCalendar] (
    [FiscalCalendarId] uniqueidentifier NOT NULL CONSTRAINT [DF_FC_Id] DEFAULT (NEWSEQUENTIALID()),
    [LegalEntityId]    uniqueidentifier NOT NULL,
    [CalendarName]     nvarchar(100) NOT NULL,
    [FiscalYearStartMonth] int NOT NULL CONSTRAINT [DF_FC_Month] DEFAULT (1),
    [IsDefault]        bit NOT NULL CONSTRAINT [DF_FC_Default] DEFAULT (1),
    CONSTRAINT [PK_FiscalCalendar] PRIMARY KEY CLUSTERED ([FiscalCalendarId]),
    CONSTRAINT [FK_FC_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId]),
    CONSTRAINT [CK_FC_Month] CHECK ([FiscalYearStartMonth] BETWEEN 1 AND 12)
);

IF OBJECT_ID(N'org.Period', N'U') IS NULL
CREATE TABLE [org].[Period] (
    [PeriodId]       uniqueidentifier NOT NULL CONSTRAINT [DF_Per_Id] DEFAULT (NEWSEQUENTIALID()),
    [FiscalCalendarId] uniqueidentifier NOT NULL,
    [FiscalYear]     int NOT NULL,
    [PeriodNo]       int NOT NULL,
    [PeriodName]     nvarchar(50) NOT NULL,
    [PeriodType]     nvarchar(20) NOT NULL CONSTRAINT [DF_Per_Type] DEFAULT (N'Month'),
    [StartDate]      date NOT NULL,
    [EndDate]        date NOT NULL,
    [IsClosed]       bit NOT NULL CONSTRAINT [DF_Per_Closed] DEFAULT (0),
    CONSTRAINT [PK_Period] PRIMARY KEY CLUSTERED ([PeriodId]),
    CONSTRAINT [FK_Per_Calendar] FOREIGN KEY ([FiscalCalendarId]) REFERENCES [org].[FiscalCalendar]([FiscalCalendarId]),
    CONSTRAINT [UQ_Period] UNIQUE ([FiscalCalendarId],[FiscalYear],[PeriodNo]),
    CONSTRAINT [CK_Period_Range] CHECK ([EndDate] > [StartDate]),
    CONSTRAINT [CK_Period_Type] CHECK ([PeriodType] IN (N'Month',N'Quarter',N'Semester',N'Year'))
);

/* SECTION 3 — BALANCED SCORECARD CORE */
IF OBJECT_ID(N'bsc.Perspective', N'U') IS NULL
CREATE TABLE [bsc].[Perspective] (
    [PerspectiveId]   uniqueidentifier NOT NULL CONSTRAINT [DF_Persp_Id] DEFAULT (NEWSEQUENTIALID()),
    [PerspectiveCode] nvarchar(20) NOT NULL,
    [PerspectiveName] nvarchar(200) NOT NULL,
    [Description]     nvarchar(1000) NULL,
    [Sequence]        int NOT NULL CONSTRAINT [DF_Persp_Seq] DEFAULT (1),
    [IsActive]        bit NOT NULL CONSTRAINT [DF_Persp_Active] DEFAULT (1),
    CONSTRAINT [PK_Perspective] PRIMARY KEY CLUSTERED ([PerspectiveId]),
    CONSTRAINT [UQ_Perspective_Code] UNIQUE ([PerspectiveCode])
);

IF OBJECT_ID(N'bsc.StrategicTheme', N'U') IS NULL
CREATE TABLE [bsc].[StrategicTheme] (
    [StrategicThemeId] uniqueidentifier NOT NULL CONSTRAINT [DF_Theme_Id] DEFAULT (NEWSEQUENTIALID()),
    [PerspectiveId]    uniqueidentifier NOT NULL,
    [ThemeCode]        nvarchar(20) NOT NULL,
    [ThemeName]        nvarchar(200) NOT NULL,
    [IsActive]         bit NOT NULL CONSTRAINT [DF_Theme_Active] DEFAULT (1),
    CONSTRAINT [PK_StrategicTheme] PRIMARY KEY CLUSTERED ([StrategicThemeId]),
    CONSTRAINT [UQ_Theme_Code] UNIQUE ([ThemeCode]),
    CONSTRAINT [FK_Theme_Persp] FOREIGN KEY ([PerspectiveId]) REFERENCES [bsc].[Perspective]([PerspectiveId])
);

IF OBJECT_ID(N'bsc.Objective', N'U') IS NULL
CREATE TABLE [bsc].[Objective] (
    [ObjectiveId]       uniqueidentifier NOT NULL CONSTRAINT [DF_Obj_Id] DEFAULT (NEWSEQUENTIALID()),
    [PerspectiveId]     uniqueidentifier NOT NULL,
    [StrategicThemeId]  uniqueidentifier NULL,
    [ParentObjectiveId] uniqueidentifier NULL,
    [ObjectiveCode]     nvarchar(30) NOT NULL,
    [ObjectiveName]     nvarchar(300) NOT NULL,
    [Statement]         nvarchar(2000) NULL,
    [OwnerEmployeeId]   uniqueidentifier NULL,
    [LegalEntityId]     uniqueidentifier NULL,
    [IsActive]          bit NOT NULL CONSTRAINT [DF_Obj_Active] DEFAULT (1),
    [ValidFrom]         date NOT NULL CONSTRAINT [DF_Obj_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]           date NULL,
    [ArchivedAt]        datetime2(7) NULL,
    CONSTRAINT [PK_Objective] PRIMARY KEY CLUSTERED ([ObjectiveId]),
    CONSTRAINT [UQ_Objective_Code] UNIQUE ([ObjectiveCode]),
    CONSTRAINT [FK_Obj_Persp] FOREIGN KEY ([PerspectiveId]) REFERENCES [bsc].[Perspective]([PerspectiveId]),
    CONSTRAINT [FK_Obj_Theme] FOREIGN KEY ([StrategicThemeId]) REFERENCES [bsc].[StrategicTheme]([StrategicThemeId]),
    CONSTRAINT [FK_Obj_Parent] FOREIGN KEY ([ParentObjectiveId]) REFERENCES [bsc].[Objective]([ObjectiveId]),
    CONSTRAINT [FK_Obj_Owner] FOREIGN KEY ([OwnerEmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [FK_Obj_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId])
);

IF OBJECT_ID(N'bsc.ObjectiveLink', N'U') IS NULL
CREATE TABLE [bsc].[ObjectiveLink] (
    [ObjectiveLinkId] uniqueidentifier NOT NULL CONSTRAINT [DF_OL_Id] DEFAULT (NEWSEQUENTIALID()),
    [FromObjectiveId] uniqueidentifier NOT NULL,
    [ToObjectiveId]   uniqueidentifier NOT NULL,
    [LinkType]        nvarchar(30) NOT NULL CONSTRAINT [DF_OL_Type] DEFAULT (N'Causes'),
    [Weight]          decimal(5,2) NOT NULL CONSTRAINT [DF_OL_Weight] DEFAULT (100),
    [PosX]            decimal(10,2) NULL,
    [PosY]            decimal(10,2) NULL,
    [LayoutVersion]   int NULL,
    CONSTRAINT [PK_ObjectiveLink] PRIMARY KEY CLUSTERED ([ObjectiveLinkId]),
    CONSTRAINT [FK_OL_From] FOREIGN KEY ([FromObjectiveId]) REFERENCES [bsc].[Objective]([ObjectiveId]),
    CONSTRAINT [FK_OL_To]   FOREIGN KEY ([ToObjectiveId])   REFERENCES [bsc].[Objective]([ObjectiveId]),
    CONSTRAINT [CK_OL_NoSelf] CHECK ([FromObjectiveId] <> [ToObjectiveId])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ObjectiveLink' AND object_id = OBJECT_ID(N'bsc.ObjectiveLink'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ObjectiveLink] ON [bsc].[ObjectiveLink]([FromObjectiveId],[ToObjectiveId]);

IF OBJECT_ID(N'bsc.StrategyMapVersion', N'U') IS NULL
CREATE TABLE [bsc].[StrategyMapVersion] (
    [StrategyMapVersionId] uniqueidentifier NOT NULL CONSTRAINT [DF_SMV_Id] DEFAULT (NEWSEQUENTIALID()),
    [VersionName]   nvarchar(100) NOT NULL,
    [LegalEntityId] uniqueidentifier NULL,
    [EffectiveFrom] date NOT NULL,
    [EffectiveTo]   date NULL,
    [CreatedBy]     uniqueidentifier NULL,
    [CreatedAt]     datetime2(7) NOT NULL CONSTRAINT [DF_SMV_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_StrategyMapVersion] PRIMARY KEY CLUSTERED ([StrategyMapVersionId])
);

IF OBJECT_ID(N'bsc.UnitOfMeasure', N'U') IS NULL
CREATE TABLE [bsc].[UnitOfMeasure] (
    [UnitOfMeasureId] uniqueidentifier NOT NULL CONSTRAINT [DF_UOM_Id] DEFAULT (NEWSEQUENTIALID()),
    [UOMCode]         nvarchar(20) NOT NULL,
    [UOMName]         nvarchar(100) NOT NULL,
    [UOMType]         nvarchar(30) NOT NULL CONSTRAINT [DF_UOM_Type] DEFAULT (N'Number'),
    CONSTRAINT [PK_UnitOfMeasure] PRIMARY KEY CLUSTERED ([UnitOfMeasureId]),
    CONSTRAINT [UQ_UOM_Code] UNIQUE ([UOMCode])
);

IF OBJECT_ID(N'bsc.KPI', N'U') IS NULL
CREATE TABLE [bsc].[KPI] (
    [KPIId]            uniqueidentifier NOT NULL CONSTRAINT [DF_KPI_Id] DEFAULT (NEWSEQUENTIALID()),
    [ObjectiveId]      uniqueidentifier NOT NULL,
    [KPICode]          nvarchar(30) NOT NULL,
    [KPIName]          nvarchar(300) NOT NULL,
    [UnitOfMeasureId]  uniqueidentifier NOT NULL,
    [Direction]        nvarchar(20) NOT NULL CONSTRAINT [DF_KPI_Dir] DEFAULT (N'HigherIsBetter'),
    [Frequency]        nvarchar(20) NOT NULL CONSTRAINT [DF_KPI_Freq] DEFAULT (N'Monthly'),
    [DataType]         nvarchar(20) NOT NULL CONSTRAINT [DF_KPI_DataType] DEFAULT (N'Decimal'),
    [Formula]          nvarchar(2000) NULL,
    [AggregationMethod] nvarchar(30) NOT NULL CONSTRAINT [DF_KPI_Agg] DEFAULT (N'Sum'),
    [IsActive]         bit NOT NULL CONSTRAINT [DF_KPI_Active] DEFAULT (1),
    [ValidFrom]        date NOT NULL CONSTRAINT [DF_KPI_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]          date NULL,
    [ArchivedAt]       datetime2(7) NULL,
    CONSTRAINT [PK_KPI] PRIMARY KEY CLUSTERED ([KPIId]),
    CONSTRAINT [UQ_KPI_Code] UNIQUE ([KPICode]),
    CONSTRAINT [FK_KPI_Obj] FOREIGN KEY ([ObjectiveId]) REFERENCES [bsc].[Objective]([ObjectiveId]),
    CONSTRAINT [FK_KPI_UOM] FOREIGN KEY ([UnitOfMeasureId]) REFERENCES [bsc].[UnitOfMeasure]([UnitOfMeasureId]),
    CONSTRAINT [CK_KPI_Dir] CHECK ([Direction] IN (N'HigherIsBetter',N'LowerIsBetter',N'TargetExact')),
    CONSTRAINT [CK_KPI_Freq] CHECK ([Frequency] IN (N'Daily',N'Weekly',N'Monthly',N'Quarterly',N'Semiannual',N'Annual')),
    CONSTRAINT [CK_KPI_Agg] CHECK ([AggregationMethod] IN (N'Sum',N'Avg',N'Last',N'Weighted'))
);

IF OBJECT_ID(N'bsc.KPIOrgUnit', N'U') IS NULL
CREATE TABLE [bsc].[KPIOrgUnit] (
    [KPIOrgUnitId] uniqueidentifier NOT NULL CONSTRAINT [DF_KOU_Id] DEFAULT (NEWSEQUENTIALID()),
    [KPIId]        uniqueidentifier NOT NULL,
    [OrgUnitId]    uniqueidentifier NOT NULL,
    [IsPrimary]    bit NOT NULL CONSTRAINT [DF_KOU_Primary] DEFAULT (0),
    [ValidFrom]    date NOT NULL CONSTRAINT [DF_KOU_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]      date NULL,
    CONSTRAINT [PK_KPIOrgUnit] PRIMARY KEY CLUSTERED ([KPIOrgUnitId]),
    CONSTRAINT [UQ_KPIOrgUnit] UNIQUE ([KPIId],[OrgUnitId]),
    CONSTRAINT [FK_KOU_KPI] FOREIGN KEY ([KPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_KOU_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId])
);

IF OBJECT_ID(N'bsc.KPITarget', N'U') IS NULL
CREATE TABLE [bsc].[KPITarget] (
    [KPITargetId]  uniqueidentifier NOT NULL CONSTRAINT [DF_KT_Id] DEFAULT (NEWSEQUENTIALID()),
    [KPIId]        uniqueidentifier NOT NULL,
    [OrgUnitId]    uniqueidentifier NOT NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [TargetValue]  decimal(18,4) NOT NULL,
    [ThresholdGreen] decimal(18,4) NULL,
    [ThresholdAmber] decimal(18,4) NULL,
    [ThresholdRed]   decimal(18,4) NULL,
    [Weight]       decimal(5,2) NOT NULL CONSTRAINT [DF_KT_Weight] DEFAULT (1),
    [CurrencyId]           uniqueidentifier NULL,
    [OriginalTargetValue]  decimal(18,4) NULL,
    [ConvertedTargetValue] decimal(18,4) NULL,
    [ExchangeRateUsed]     decimal(18,8) NULL,
    [RateDate]             date NULL,
    [CreatedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_KT_Created] DEFAULT (SYSUTCDATETIME()),
    [Status]       nvarchar(20) NOT NULL CONSTRAINT [DF_KT_Status] DEFAULT (N'Draft'),
    CONSTRAINT [PK_KPITarget] PRIMARY KEY CLUSTERED ([KPITargetId]),
    CONSTRAINT [UQ_KPITarget] UNIQUE ([KPIId],[OrgUnitId],[PeriodId]),
    CONSTRAINT [FK_KT_KPI] FOREIGN KEY ([KPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_KT_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_KT_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId]),
    CONSTRAINT [FK_KT_Currency] FOREIGN KEY ([CurrencyId]) REFERENCES [org].[Currency]([CurrencyId]),
    CONSTRAINT [CK_KT_Status] CHECK ([Status] IN (N'Draft',N'Submitted',N'Approved',N'Rejected'))
);

IF OBJECT_ID(N'bsc.KPIMeasurement', N'U') IS NULL
CREATE TABLE [bsc].[KPIMeasurement] (
    [KPIMeasurementId] uniqueidentifier NOT NULL CONSTRAINT [DF_KM_Id] DEFAULT (NEWSEQUENTIALID()),
    [KPIId]        uniqueidentifier NOT NULL,
    [OrgUnitId]    uniqueidentifier NOT NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [ActualValue]  decimal(18,4) NOT NULL,
    [TargetValueAtCalc] decimal(18,4) NULL,
    [Variance]          decimal(18,4) NULL,
    [AchievementPct]    decimal(9,4)  NULL,
    [RAGStatus]         nvarchar(10)  NULL,
    [SourceSystem] nvarchar(50) NULL,
    [LoadBatchId]  uniqueidentifier NULL,
    [CollectedAt]  datetime2(7) NOT NULL CONSTRAINT [DF_KM_Collected] DEFAULT (SYSUTCDATETIME()),
    [VerifiedBy]   uniqueidentifier NULL,
    [VerifiedAt]   datetime2(7) NULL,
    [CurrencyId]           uniqueidentifier NULL,
    [OriginalActualValue]  decimal(18,4) NULL,
    [ConvertedActualValue] decimal(18,4) NULL,
    [ExchangeRateUsed]     decimal(18,8) NULL,
    [RateDate]             date NULL,
    CONSTRAINT [PK_KPIMeasurement] PRIMARY KEY CLUSTERED ([KPIMeasurementId]),
    CONSTRAINT [UQ_KPIMeasurement] UNIQUE ([KPIId],[OrgUnitId],[PeriodId],[SourceSystem]),
    CONSTRAINT [FK_KM_KPI] FOREIGN KEY ([KPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_KM_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_KM_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId]),
    CONSTRAINT [FK_KM_Currency] FOREIGN KEY ([CurrencyId]) REFERENCES [org].[Currency]([CurrencyId]),
    CONSTRAINT [CK_KM_RAG] CHECK ([RAGStatus] IS NULL OR [RAGStatus] IN (N'Red',N'Amber',N'Green',N'None'))
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'CCI_KPIMeasurement' AND object_id = OBJECT_ID(N'bsc.KPIMeasurement'))
    CREATE NONCLUSTERED COLUMNSTORE INDEX [CCI_KPIMeasurement] ON [bsc].[KPIMeasurement]
        ([KPIId],[OrgUnitId],[PeriodId],[ActualValue],[AchievementPct],[RAGStatus]);

/* SECTION 3b — SCORECARD CALCULATION ENGINE */
IF OBJECT_ID(N'bsc.ScoreCalculationRun', N'U') IS NULL
CREATE TABLE [bsc].[ScoreCalculationRun] (
    [ScoreCalculationRunId] uniqueidentifier NOT NULL CONSTRAINT [DF_SCR_Id] DEFAULT (NEWSEQUENTIALID()),
    [RunCode]          nvarchar(40) NOT NULL,
    [PeriodId]         uniqueidentifier NOT NULL,
    [OrgUnitId]        uniqueidentifier NULL,
    [LegalEntityId]    uniqueidentifier NULL,
    [CalculationVersion] int NOT NULL CONSTRAINT [DF_SCR_Ver] DEFAULT (1),
    [Status]           nvarchar(20) NOT NULL CONSTRAINT [DF_SCR_Status] DEFAULT (N'Pending'),
    [StartedAt]        datetime2(7) NULL,
    [CompletedAt]      datetime2(7) NULL,
    [ErrorMessage]     nvarchar(2000) NULL,
    [TriggeredBy]      uniqueidentifier NULL,
    [IsFinal]          bit NOT NULL CONSTRAINT [DF_SCR_Final] DEFAULT (0),
    [CreatedAt]        datetime2(7) NOT NULL CONSTRAINT [DF_SCR_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_ScoreCalculationRun] PRIMARY KEY CLUSTERED ([ScoreCalculationRunId]),
    CONSTRAINT [UQ_ScoreCalculationRun] UNIQUE ([RunCode]),
    CONSTRAINT [FK_SCR_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId]),
    CONSTRAINT [FK_SCR_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_SCR_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId]),
    CONSTRAINT [CK_SCR_Status] CHECK ([Status] IN (N'Pending',N'Running',N'Completed',N'Failed',N'RolledBack'))
);

IF OBJECT_ID(N'bsc.ScorecardLine', N'U') IS NULL
CREATE TABLE [bsc].[ScorecardLine] (
    [ScorecardLineId] uniqueidentifier NOT NULL CONSTRAINT [DF_SCL_Id] DEFAULT (NEWSEQUENTIALID()),
    [ScoreCalculationRunId] uniqueidentifier NOT NULL,
    [ScorecardId]     uniqueidentifier NULL,
    [OrgUnitId]       uniqueidentifier NOT NULL,
    [PerspectiveId]   uniqueidentifier NULL,
    [ObjectiveId]     uniqueidentifier NULL,
    [KPIId]           uniqueidentifier NULL,
    [LineType]        nvarchar(20) NOT NULL,
    [RawScore]        decimal(9,4) NULL,
    [WeightedScore]   decimal(9,4) NULL,
    [Weight]          decimal(5,2) NULL,
    [AchievementPct]  decimal(9,4) NULL,
    [RAGStatus]       nvarchar(10) NULL,
    [CalculatedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_SCL_Calc] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_ScorecardLine] PRIMARY KEY CLUSTERED ([ScorecardLineId]),
    CONSTRAINT [FK_SCL_Run] FOREIGN KEY ([ScoreCalculationRunId]) REFERENCES [bsc].[ScoreCalculationRun]([ScoreCalculationRunId]),
    CONSTRAINT [FK_SCL_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [CK_SCL_Type] CHECK ([LineType] IN (N'KPI',N'Objective',N'Perspective',N'Scorecard'))
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SCL_Run' AND object_id = OBJECT_ID(N'bsc.ScorecardLine'))
    CREATE NONCLUSTERED INDEX [IX_SCL_Run] ON [bsc].[ScorecardLine]([ScoreCalculationRunId],[LineType]);

IF OBJECT_ID(N'bsc.Scorecard', N'U') IS NULL
CREATE TABLE [bsc].[Scorecard] (
    [ScorecardId]  uniqueidentifier NOT NULL CONSTRAINT [DF_SC_Id] DEFAULT (NEWSEQUENTIALID()),
    [OrgUnitId]    uniqueidentifier NOT NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [Status]       nvarchar(20) NOT NULL CONSTRAINT [DF_SC_Status] DEFAULT (N'Draft'),
    [PerspectiveWeightsJson] nvarchar(max) NULL,
    [OverallScore] decimal(9,4) NULL,
    [OverallRAG]   nvarchar(10) NULL,
    [LastCalculationRunId] uniqueidentifier NULL,
    [CreatedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_SC_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Scorecard] PRIMARY KEY CLUSTERED ([ScorecardId]),
    CONSTRAINT [UQ_Scorecard] UNIQUE ([OrgUnitId],[PeriodId]),
    CONSTRAINT [FK_SC_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_SC_Period]  FOREIGN KEY ([PeriodId])  REFERENCES [org].[Period]([PeriodId]),
    CONSTRAINT [FK_SC_LastRun] FOREIGN KEY ([LastCalculationRunId]) REFERENCES [bsc].[ScoreCalculationRun]([ScoreCalculationRunId]),
    CONSTRAINT [CK_SC_Status] CHECK ([Status] IN (N'Draft',N'Submitted',N'Approved',N'Published',N'Rejected'))
);

IF OBJECT_ID(N'bsc.ScorecardSnapshot', N'U') IS NULL
CREATE TABLE [bsc].[ScorecardSnapshot] (
    [SnapshotId]   uniqueidentifier NOT NULL CONSTRAINT [DF_SS_Id] DEFAULT (NEWSEQUENTIALID()),
    [ScorecardId]  uniqueidentifier NOT NULL,
    [ScoreCalculationRunId] uniqueidentifier NULL,
    [PerspectiveId] uniqueidentifier NULL,
    [ObjectiveId]  uniqueidentifier NULL,
    [Score]        decimal(9,2) NOT NULL,
    [CapturedAt]   datetime2(7) NOT NULL CONSTRAINT [DF_SS_Captured] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_ScorecardSnapshot] PRIMARY KEY CLUSTERED ([SnapshotId]),
    CONSTRAINT [FK_SS_Scorecard] FOREIGN KEY ([ScorecardId]) REFERENCES [bsc].[Scorecard]([ScorecardId]),
    CONSTRAINT [FK_SS_Run] FOREIGN KEY ([ScoreCalculationRunId]) REFERENCES [bsc].[ScoreCalculationRun]([ScoreCalculationRunId]),
    CONSTRAINT [FK_SS_Persp] FOREIGN KEY ([PerspectiveId]) REFERENCES [bsc].[Perspective]([PerspectiveId]),
    CONSTRAINT [FK_SS_Obj]   FOREIGN KEY ([ObjectiveId])  REFERENCES [bsc].[Objective]([ObjectiveId])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SS_Scorecard' AND object_id = OBJECT_ID(N'bsc.ScorecardSnapshot'))
    CREATE NONCLUSTERED INDEX [IX_SS_Scorecard] ON [bsc].[ScorecardSnapshot]([ScorecardId],[CapturedAt] DESC);

IF OBJECT_ID(N'bsc.ScorecardComment', N'U') IS NULL
CREATE TABLE [bsc].[ScorecardComment] (
    [CommentId]    uniqueidentifier NOT NULL CONSTRAINT [DF_SCM_Id] DEFAULT (NEWSEQUENTIALID()),
    [ScorecardId]  uniqueidentifier NOT NULL,
    [PerspectiveId] uniqueidentifier NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [CommentText]  nvarchar(4000) NOT NULL,
    [AuthorEmployeeId] uniqueidentifier NOT NULL,
    [CreatedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_SCM_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_ScorecardComment] PRIMARY KEY CLUSTERED ([CommentId]),
    CONSTRAINT [FK_SCM_Scorecard] FOREIGN KEY ([ScorecardId]) REFERENCES [bsc].[Scorecard]([ScorecardId]),
    CONSTRAINT [FK_SCM_Persp] FOREIGN KEY ([PerspectiveId]) REFERENCES [bsc].[Perspective]([PerspectiveId]),
    CONSTRAINT [FK_SCM_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId])
);

IF OBJECT_ID(N'bsc.WeightingRule', N'U') IS NULL
CREATE TABLE [bsc].[WeightingRule] (
    [WeightingRuleId] uniqueidentifier NOT NULL CONSTRAINT [DF_WR_Id] DEFAULT (NEWSEQUENTIALID()),
    [ScopeType]    nvarchar(30) NOT NULL,
    [ScopeId]      uniqueidentifier NOT NULL,
    [OrgUnitId]    uniqueidentifier NULL,
    [PeriodId]     uniqueidentifier NULL,
    [Weight]       decimal(5,2) NOT NULL,
    [ValidFrom]    date NOT NULL CONSTRAINT [DF_WR_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]      date NULL,
    CONSTRAINT [PK_WeightingRule] PRIMARY KEY CLUSTERED ([WeightingRuleId]),
    CONSTRAINT [CK_WR_Scope] CHECK ([ScopeType] IN (N'Perspective',N'Objective',N'KPI')),
    CONSTRAINT [CK_WR_Weight] CHECK ([Weight] >= 0 AND [Weight] <= 100)
);

IF OBJECT_ID(N'bsc.ScoringBand', N'U') IS NULL
CREATE TABLE [bsc].[ScoringBand] (
    [ScoringBandId] uniqueidentifier NOT NULL CONSTRAINT [DF_SB_Id] DEFAULT (NEWSEQUENTIALID()),
    [KPIId]         uniqueidentifier NULL,
    [MinValue]      decimal(18,4) NOT NULL,
    [MaxValue]      decimal(18,4) NOT NULL,
    [Score]         decimal(5,2) NOT NULL,
    [ColorCode]     nvarchar(20) NOT NULL,
    CONSTRAINT [PK_ScoringBand] PRIMARY KEY CLUSTERED ([ScoringBandId]),
    CONSTRAINT [CK_SB_Range] CHECK ([MaxValue] > [MinValue])
);

/* SECTION 4 — CASCADING */
IF OBJECT_ID(N'bsc.CascadeMap', N'U') IS NULL
CREATE TABLE [bsc].[CascadeMap] (
    [CascadeMapId]  uniqueidentifier NOT NULL CONSTRAINT [DF_CM_Id] DEFAULT (NEWSEQUENTIALID()),
    [SourceKPIId]   uniqueidentifier NOT NULL,
    [TargetKPIId]   uniqueidentifier NOT NULL,
    [CascadeType]   nvarchar(30) NOT NULL,
    [AllocationMethod] nvarchar(30) NULL,
    [FormulaExpression] nvarchar(2000) NULL,
    [PreserveManualAdjustments] bit NOT NULL CONSTRAINT [DF_CM_Preserve] DEFAULT (1),
    [ValidFrom]     date NOT NULL CONSTRAINT [DF_CM_ValidFrom] DEFAULT (CONVERT(date, SYSUTCDATETIME())),
    [ValidTo]       date NULL,
    CONSTRAINT [PK_CascadeMap] PRIMARY KEY CLUSTERED ([CascadeMapId]),
    CONSTRAINT [UQ_CascadeMap] UNIQUE ([SourceKPIId],[TargetKPIId]),
    CONSTRAINT [FK_CM_Source] FOREIGN KEY ([SourceKPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_CM_Target] FOREIGN KEY ([TargetKPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [CK_CM_Type] CHECK ([CascadeType] IN (N'Copy',N'Allocate',N'Formula'))
);

IF OBJECT_ID(N'bsc.AllocationRule', N'U') IS NULL
CREATE TABLE [bsc].[AllocationRule] (
    [AllocationRuleId] uniqueidentifier NOT NULL CONSTRAINT [DF_AR_Id] DEFAULT (NEWSEQUENTIALID()),
    [CascadeMapId]  uniqueidentifier NOT NULL,
    [OrgUnitId]     uniqueidentifier NOT NULL,
    [FactorValue]   decimal(18,6) NOT NULL,
    [PeriodId]      uniqueidentifier NULL,
    CONSTRAINT [PK_AllocationRule] PRIMARY KEY CLUSTERED ([AllocationRuleId]),
    CONSTRAINT [FK_AR_CascadeMap] FOREIGN KEY ([CascadeMapId]) REFERENCES [bsc].[CascadeMap]([CascadeMapId]),
    CONSTRAINT [FK_AR_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId])
);

IF OBJECT_ID(N'bsc.CascadeRun', N'U') IS NULL
CREATE TABLE [bsc].[CascadeRun] (
    [CascadeRunId] uniqueidentifier NOT NULL CONSTRAINT [DF_CR_Id] DEFAULT (NEWSEQUENTIALID()),
    [RunCode]      nvarchar(40) NOT NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [Status]       nvarchar(20) NOT NULL CONSTRAINT [DF_CR_Status] DEFAULT (N'Pending'),
    [StartedAt]    datetime2(7) NULL,
    [CompletedAt]  datetime2(7) NULL,
    [ErrorMessage] nvarchar(2000) NULL,
    [TriggeredBy]  uniqueidentifier NULL,
    [CreatedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_CR_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_CascadeRun] PRIMARY KEY CLUSTERED ([CascadeRunId]),
    CONSTRAINT [UQ_CascadeRun] UNIQUE ([RunCode]),
    CONSTRAINT [FK_CR_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId]),
    CONSTRAINT [CK_CR_Status] CHECK ([Status] IN (N'Pending',N'Running',N'Completed',N'Failed',N'Partial'))
);

IF OBJECT_ID(N'bsc.CascadeRunStep', N'U') IS NULL
CREATE TABLE [bsc].[CascadeRunStep] (
    [CascadeRunStepId] uniqueidentifier NOT NULL CONSTRAINT [DF_CRS_Id] DEFAULT (NEWSEQUENTIALID()),
    [CascadeRunId]  uniqueidentifier NOT NULL,
    [CascadeMapId]  uniqueidentifier NOT NULL,
    [StepOrder]     int NOT NULL,
    [Status]        nvarchar(20) NOT NULL CONSTRAINT [DF_CRS_Status] DEFAULT (N'Pending'),
    [ErrorMessage]  nvarchar(2000) NULL,
    [ProcessedAt]   datetime2(7) NULL,
    CONSTRAINT [PK_CascadeRunStep] PRIMARY KEY CLUSTERED ([CascadeRunStepId]),
    CONSTRAINT [FK_CRS_Run] FOREIGN KEY ([CascadeRunId]) REFERENCES [bsc].[CascadeRun]([CascadeRunId]),
    CONSTRAINT [FK_CRS_Map] FOREIGN KEY ([CascadeMapId]) REFERENCES [bsc].[CascadeMap]([CascadeMapId])
);

IF OBJECT_ID(N'bsc.CascadeLineage', N'U') IS NULL
CREATE TABLE [bsc].[CascadeLineage] (
    [CascadeLineageId] uniqueidentifier NOT NULL CONSTRAINT [DF_CL_Id] DEFAULT (NEWSEQUENTIALID()),
    [CascadeRunId]  uniqueidentifier NULL,
    [ParentKPIId]   uniqueidentifier NOT NULL,
    [ChildKPIId]    uniqueidentifier NOT NULL,
    [OrgUnitId]     uniqueidentifier NOT NULL,
    [PeriodId]      uniqueidentifier NOT NULL,
    [ComputedValue] decimal(18,4) NOT NULL,
    [RunId]         uniqueidentifier NOT NULL,
    [ComputedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_CL_Computed] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_CascadeLineage] PRIMARY KEY CLUSTERED ([CascadeLineageId]),
    CONSTRAINT [FK_CL_Parent] FOREIGN KEY ([ParentKPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_CL_Child]  FOREIGN KEY ([ChildKPIId])  REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_CL_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [FK_CL_Period]  FOREIGN KEY ([PeriodId])  REFERENCES [org].[Period]([PeriodId]),
    CONSTRAINT [FK_CL_Run] FOREIGN KEY ([CascadeRunId]) REFERENCES [bsc].[CascadeRun]([CascadeRunId])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CL_Run' AND object_id = OBJECT_ID(N'bsc.CascadeLineage'))
    CREATE NONCLUSTERED INDEX [IX_CL_Run] ON [bsc].[CascadeLineage]([CascadeRunId]);

IF OBJECT_ID(N'bsc.trg_CascadeMap_PreventCycle', N'TR') IS NOT NULL
    DROP TRIGGER [bsc].[trg_CascadeMap_PreventCycle];
EXEC(N'
CREATE TRIGGER [bsc].[trg_CascadeMap_PreventCycle]
ON [bsc].[CascadeMap]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        WITH Reach AS (
            SELECT i.[SourceKPIId] AS Src, i.[TargetKPIId] AS Tgt
            FROM inserted i
            UNION ALL
            SELECT r.Src, c.[TargetKPIId]
            FROM Reach r
            INNER JOIN [bsc].[CascadeMap] c ON c.[SourceKPIId] = r.Tgt
        )
        SELECT 1 FROM Reach WHERE Src = Tgt
    )
    BEGIN
        RAISERROR(N''CascadeMap would create a cycle.'',16,1);
        ROLLBACK TRANSACTION;
    END
END;
');

/* SECTION 5 — DATA QUALITY */
IF OBJECT_ID(N'bsc.ValidationRule', N'U') IS NULL
CREATE TABLE [bsc].[ValidationRule] (
    [ValidationRuleId] uniqueidentifier NOT NULL CONSTRAINT [DF_VR_Id] DEFAULT (NEWSEQUENTIALID()),
    [KPIId]        uniqueidentifier NULL,
    [RuleType]     nvarchar(30) NOT NULL,
    [Expression]   nvarchar(2000) NOT NULL,
    [Severity]     nvarchar(20) NOT NULL CONSTRAINT [DF_VR_Sev] DEFAULT (N'Error'),
    CONSTRAINT [PK_ValidationRule] PRIMARY KEY CLUSTERED ([ValidationRuleId]),
    CONSTRAINT [CK_VR_Sev] CHECK ([Severity] IN (N'Info',N'Warning',N'Error'))
);

IF OBJECT_ID(N'bsc.DataLoadBatch', N'U') IS NULL
CREATE TABLE [bsc].[DataLoadBatch] (
    [DataLoadBatchId] uniqueidentifier NOT NULL CONSTRAINT [DF_DLB_Id] DEFAULT (NEWSEQUENTIALID()),
    [SourceSystem] nvarchar(50) NOT NULL,
    [LoadedAt]     datetime2(7) NOT NULL CONSTRAINT [DF_DLB_Loaded] DEFAULT (SYSUTCDATETIME()),
    [LoadedBy]     uniqueidentifier NULL,
    [RowCount]     int NOT NULL CONSTRAINT [DF_DLB_Rows] DEFAULT (0),
    [Status]       nvarchar(20) NOT NULL CONSTRAINT [DF_DLB_Status] DEFAULT (N'Pending'),
    CONSTRAINT [PK_DataLoadBatch] PRIMARY KEY CLUSTERED ([DataLoadBatchId])
);

IF OBJECT_ID(N'bsc.ValidationResult', N'U') IS NULL
CREATE TABLE [bsc].[ValidationResult] (
    [ValidationResultId] uniqueidentifier NOT NULL CONSTRAINT [DF_VRes_Id] DEFAULT (NEWSEQUENTIALID()),
    [ValidationRuleId] uniqueidentifier NOT NULL,
    [DataLoadBatchId]  uniqueidentifier NULL,
    [KPIMeasurementId] uniqueidentifier NULL,
    [Severity]         nvarchar(20) NOT NULL,
    [ErrorDescription] nvarchar(2000) NOT NULL,
    [ResolutionStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_VRes_Status] DEFAULT (N'Open'),
    [ResolvedAt]       datetime2(7) NULL,
    [ResolvedBy]       uniqueidentifier NULL,
    [CreatedAt]        datetime2(7) NOT NULL CONSTRAINT [DF_VRes_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_ValidationResult] PRIMARY KEY CLUSTERED ([ValidationResultId]),
    CONSTRAINT [FK_VRes_Rule] FOREIGN KEY ([ValidationRuleId]) REFERENCES [bsc].[ValidationRule]([ValidationRuleId]),
    CONSTRAINT [FK_VRes_Batch] FOREIGN KEY ([DataLoadBatchId]) REFERENCES [bsc].[DataLoadBatch]([DataLoadBatchId]),
    CONSTRAINT [FK_VRes_Measurement] FOREIGN KEY ([KPIMeasurementId]) REFERENCES [bsc].[KPIMeasurement]([KPIMeasurementId]),
    CONSTRAINT [CK_VRes_Status] CHECK ([ResolutionStatus] IN (N'Open',N'Resolved',N'Ignored'))
);

/* SECTION 6 — INITIATIVES + BENCHMARKING */
IF OBJECT_ID(N'bsc.Initiative', N'U') IS NULL
CREATE TABLE [bsc].[Initiative] (
    [InitiativeId] uniqueidentifier NOT NULL CONSTRAINT [DF_Init_Id] DEFAULT (NEWSEQUENTIALID()),
    [ObjectiveId]  uniqueidentifier NOT NULL,
    [InitiativeCode] nvarchar(30) NOT NULL,
    [InitiativeName] nvarchar(300) NOT NULL,
    [OwnerEmployeeId] uniqueidentifier NULL,
    [Budget]       decimal(18,2) NULL,
    [StartDate]    date NULL,
    [EndDate]      date NULL,
    [Status]       nvarchar(20) NOT NULL CONSTRAINT [DF_Init_Status] DEFAULT (N'Planned'),
    [LegalEntityId] uniqueidentifier NULL,
    CONSTRAINT [PK_Initiative] PRIMARY KEY CLUSTERED ([InitiativeId]),
    CONSTRAINT [UQ_Initiative_Code] UNIQUE ([InitiativeCode]),
    CONSTRAINT [FK_Init_Obj] FOREIGN KEY ([ObjectiveId]) REFERENCES [bsc].[Objective]([ObjectiveId]),
    CONSTRAINT [FK_Init_Owner] FOREIGN KEY ([OwnerEmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [FK_Init_LegalEntity] FOREIGN KEY ([LegalEntityId]) REFERENCES [org].[LegalEntity]([LegalEntityId]),
    CONSTRAINT [CK_Init_Status] CHECK ([Status] IN (N'Planned',N'Active',N'OnHold',N'Completed',N'Cancelled'))
);

IF OBJECT_ID(N'bsc.InitiativeKPI', N'U') IS NULL
CREATE TABLE [bsc].[InitiativeKPI] (
    [InitiativeKPIId] uniqueidentifier NOT NULL CONSTRAINT [DF_IK_Id] DEFAULT (NEWSEQUENTIALID()),
    [InitiativeId] uniqueidentifier NOT NULL,
    [KPIId]        uniqueidentifier NOT NULL,
    CONSTRAINT [PK_InitiativeKPI] PRIMARY KEY CLUSTERED ([InitiativeKPIId]),
    CONSTRAINT [UQ_InitiativeKPI] UNIQUE ([InitiativeId],[KPIId]),
    CONSTRAINT [FK_IK_Init] FOREIGN KEY ([InitiativeId]) REFERENCES [bsc].[Initiative]([InitiativeId]),
    CONSTRAINT [FK_IK_KPI]  FOREIGN KEY ([KPIId]) REFERENCES [bsc].[KPI]([KPIId])
);

IF OBJECT_ID(N'bsc.InitiativeMilestone', N'U') IS NULL
CREATE TABLE [bsc].[InitiativeMilestone] (
    [InitiativeMilestoneId] uniqueidentifier NOT NULL CONSTRAINT [DF_IM_Id] DEFAULT (NEWSEQUENTIALID()),
    [InitiativeId] uniqueidentifier NOT NULL,
    [MilestoneName] nvarchar(200) NOT NULL,
    [PlannedDate]  date NULL,
    [ActualDate]   date NULL,
    [ProgressPct]  decimal(5,2) NOT NULL CONSTRAINT [DF_IM_Prog] DEFAULT (0),
    [OwnerEmployeeId] uniqueidentifier NULL,
    [Status]       nvarchar(20) NOT NULL CONSTRAINT [DF_IM_Status] DEFAULT (N'Pending'),
    CONSTRAINT [PK_InitiativeMilestone] PRIMARY KEY CLUSTERED ([InitiativeMilestoneId]),
    CONSTRAINT [FK_IM_Init] FOREIGN KEY ([InitiativeId]) REFERENCES [bsc].[Initiative]([InitiativeId]),
    CONSTRAINT [FK_IM_Owner] FOREIGN KEY ([OwnerEmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [CK_IM_Status] CHECK ([Status] IN (N'Pending',N'InProgress',N'Completed',N'Missed'))
);

IF OBJECT_ID(N'bsc.InitiativeProgress', N'U') IS NULL
CREATE TABLE [bsc].[InitiativeProgress] (
    [InitiativeProgressId] uniqueidentifier NOT NULL CONSTRAINT [DF_IP_Id] DEFAULT (NEWSEQUENTIALID()),
    [InitiativeId] uniqueidentifier NOT NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [ProgressPct]  decimal(5,2) NOT NULL,
    [Comments]     nvarchar(2000) NULL,
    [ReportedBy]   uniqueidentifier NULL,
    [ReportedAt]   datetime2(7) NOT NULL CONSTRAINT [DF_IP_Reported] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_InitiativeProgress] PRIMARY KEY CLUSTERED ([InitiativeProgressId]),
    CONSTRAINT [FK_IP_Init] FOREIGN KEY ([InitiativeId]) REFERENCES [bsc].[Initiative]([InitiativeId]),
    CONSTRAINT [FK_IP_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId])
);

IF OBJECT_ID(N'bsc.PeerGroup', N'U') IS NULL
CREATE TABLE [bsc].[PeerGroup] (
    [PeerGroupId]   uniqueidentifier NOT NULL CONSTRAINT [DF_PG_Id] DEFAULT (NEWSEQUENTIALID()),
    [PeerGroupName] nvarchar(200) NOT NULL,
    CONSTRAINT [PK_PeerGroup] PRIMARY KEY CLUSTERED ([PeerGroupId])
);

IF OBJECT_ID(N'bsc.PeerGroupMember', N'U') IS NULL
CREATE TABLE [bsc].[PeerGroupMember] (
    [PeerGroupMemberId] uniqueidentifier NOT NULL CONSTRAINT [DF_PGM_Id] DEFAULT (NEWSEQUENTIALID()),
    [PeerGroupId] uniqueidentifier NOT NULL,
    [OrgUnitId]   uniqueidentifier NOT NULL,
    CONSTRAINT [PK_PeerGroupMember] PRIMARY KEY CLUSTERED ([PeerGroupMemberId]),
    CONSTRAINT [UQ_PeerGroupMember] UNIQUE ([PeerGroupId],[OrgUnitId]),
    CONSTRAINT [FK_PGM_PeerGroup] FOREIGN KEY ([PeerGroupId]) REFERENCES [bsc].[PeerGroup]([PeerGroupId]),
    CONSTRAINT [FK_PGM_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId])
);

IF OBJECT_ID(N'bsc.Benchmark', N'U') IS NULL
CREATE TABLE [bsc].[Benchmark] (
    [BenchmarkId] uniqueidentifier NOT NULL CONSTRAINT [DF_BM_Id] DEFAULT (NEWSEQUENTIALID()),
    [KPIId]       uniqueidentifier NOT NULL,
    [PeerGroupId] uniqueidentifier NULL,
    [PeriodId]    uniqueidentifier NOT NULL,
    [BenchmarkValue] decimal(18,4) NOT NULL,
    [Source]      nvarchar(100) NULL,
    [Percentile]  decimal(5,2) NULL,
    [ComparisonType] nvarchar(30) NULL,
    CONSTRAINT [PK_Benchmark] PRIMARY KEY CLUSTERED ([BenchmarkId]),
    CONSTRAINT [FK_BM_KPI] FOREIGN KEY ([KPIId]) REFERENCES [bsc].[KPI]([KPIId]),
    CONSTRAINT [FK_BM_PeerGroup] FOREIGN KEY ([PeerGroupId]) REFERENCES [bsc].[PeerGroup]([PeerGroupId]),
    CONSTRAINT [FK_BM_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId])
);

/* SECTION 7 — SECURITY / RBAC / ABAC / RLS */
IF OBJECT_ID(N'sec.AppUser', N'U') IS NULL
CREATE TABLE [sec].[AppUser] (
    [UserId]       uniqueidentifier NOT NULL CONSTRAINT [DF_User_Id] DEFAULT (NEWSEQUENTIALID()),
    [UserName]     nvarchar(100) NOT NULL,
    [DisplayName]  nvarchar(200) NOT NULL,
    [Email]        nvarchar(256) NULL,
    [EmployeeId]   uniqueidentifier NULL,
    [ExternalObjectId] nvarchar(100) NULL,
    [IsActive]     bit NOT NULL CONSTRAINT [DF_User_Active] DEFAULT (1),
    [LastLoginAt]  datetime2(7) NULL,
    [CreatedAt]    datetime2(7) NOT NULL CONSTRAINT [DF_User_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_AppUser] PRIMARY KEY CLUSTERED ([UserId]),
    CONSTRAINT [UQ_AppUser_UserName] UNIQUE ([UserName]),
    CONSTRAINT [UQ_AppUser_ExternalObjectId] UNIQUE ([ExternalObjectId]),
    CONSTRAINT [FK_User_Emp] FOREIGN KEY ([EmployeeId]) REFERENCES [org].[Employee]([EmployeeId])
);

IF OBJECT_ID(N'sec.Role', N'U') IS NULL
CREATE TABLE [sec].[Role] (
    [RoleId]   uniqueidentifier NOT NULL CONSTRAINT [DF_Role_Id] DEFAULT (NEWSEQUENTIALID()),
    [RoleName] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    CONSTRAINT [PK_Role] PRIMARY KEY CLUSTERED ([RoleId]),
    CONSTRAINT [UQ_Role_Name] UNIQUE ([RoleName])
);

IF OBJECT_ID(N'sec.Permission', N'U') IS NULL
CREATE TABLE [sec].[Permission] (
    [PermissionId] uniqueidentifier NOT NULL CONSTRAINT [DF_Perm_Id] DEFAULT (NEWSEQUENTIALID()),
    [PermissionName] nvarchar(100) NOT NULL,
    [Resource] nvarchar(100) NOT NULL,
    [Action]   nvarchar(50) NOT NULL,
    CONSTRAINT [PK_Permission] PRIMARY KEY CLUSTERED ([PermissionId]),
    CONSTRAINT [UQ_Permission_Name] UNIQUE ([PermissionName])
);

IF OBJECT_ID(N'sec.RolePermission', N'U') IS NULL
CREATE TABLE [sec].[RolePermission] (
    [RolePermissionId] uniqueidentifier NOT NULL CONSTRAINT [DF_RP_Id] DEFAULT (NEWSEQUENTIALID()),
    [RoleId]       uniqueidentifier NOT NULL,
    [PermissionId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_RolePermission] PRIMARY KEY CLUSTERED ([RolePermissionId]),
    CONSTRAINT [UQ_RolePermission] UNIQUE ([RoleId],[PermissionId]),
    CONSTRAINT [FK_RP_Role] FOREIGN KEY ([RoleId]) REFERENCES [sec].[Role]([RoleId]),
    CONSTRAINT [FK_RP_Perm] FOREIGN KEY ([PermissionId]) REFERENCES [sec].[Permission]([PermissionId])
);

IF OBJECT_ID(N'sec.UserRole', N'U') IS NULL
CREATE TABLE [sec].[UserRole] (
    [UserRoleId] uniqueidentifier NOT NULL CONSTRAINT [DF_UR_Id] DEFAULT (NEWSEQUENTIALID()),
    [UserId] uniqueidentifier NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_UserRole] PRIMARY KEY CLUSTERED ([UserRoleId]),
    CONSTRAINT [UQ_UserRole] UNIQUE ([UserId],[RoleId]),
    CONSTRAINT [FK_UR_User] FOREIGN KEY ([UserId]) REFERENCES [sec].[AppUser]([UserId]),
    CONSTRAINT [FK_UR_Role] FOREIGN KEY ([RoleId]) REFERENCES [sec].[Role]([RoleId])
);

IF OBJECT_ID(N'sec.UserOrgAccess', N'U') IS NULL
CREATE TABLE [sec].[UserOrgAccess] (
    [UserOrgAccessId] uniqueidentifier NOT NULL CONSTRAINT [DF_UOA_Id] DEFAULT (NEWSEQUENTIALID()),
    [UserId]     uniqueidentifier NOT NULL,
    [OrgUnitId]  uniqueidentifier NOT NULL,
    [AccessLevel] nvarchar(20) NOT NULL CONSTRAINT [DF_UOA_Level] DEFAULT (N'Read'),
    CONSTRAINT [PK_UserOrgAccess] PRIMARY KEY CLUSTERED ([UserOrgAccessId]),
    CONSTRAINT [UQ_UserOrgAccess] UNIQUE ([UserId],[OrgUnitId]),
    CONSTRAINT [FK_UOA_User] FOREIGN KEY ([UserId]) REFERENCES [sec].[AppUser]([UserId]),
    CONSTRAINT [FK_UOA_OrgUnit] FOREIGN KEY ([OrgUnitId]) REFERENCES [org].[OrgUnit]([OrgUnitId]),
    CONSTRAINT [CK_UOA_Level] CHECK ([AccessLevel] IN (N'Read',N'Write',N'Approve',N'Admin'))
);

IF OBJECT_ID(N'sec.fn_TenantAccessPredicate', N'IF') IS NOT NULL
    DROP FUNCTION [sec].[fn_TenantAccessPredicate];
EXEC(N'
CREATE FUNCTION [sec].[fn_TenantAccessPredicate](@OrgUnitId uniqueidentifier)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT 1 AS fn_result
    WHERE EXISTS (
        SELECT 1
        FROM [sec].[UserOrgAccess] uoa
        INNER JOIN [org].[OrgUnitClosure] ouc
            ON ouc.[AncestorId] = uoa.[OrgUnitId]
        WHERE uoa.[UserId] = CAST(SESSION_CONTEXT(N''UserId'') AS uniqueidentifier)
          AND ouc.[DescendantId] = @OrgUnitId
    )
    OR CAST(SESSION_CONTEXT(N''IsSystemAdmin'') AS bit) = 1;
');

IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'SP_KPIMeasurement_BranchIsolation')
    DROP SECURITY POLICY [sec].[SP_KPIMeasurement_BranchIsolation];
EXEC(N'
CREATE SECURITY POLICY [sec].[SP_KPIMeasurement_BranchIsolation]
    ADD FILTER PREDICATE [sec].[fn_TenantAccessPredicate]([OrgUnitId]) ON [bsc].[KPIMeasurement],
    ADD BLOCK PREDICATE  [sec].[fn_TenantAccessPredicate]([OrgUnitId]) ON [bsc].[KPIMeasurement] AFTER INSERT
    WITH (STATE = ON);
');

IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'SP_Scorecard_Isolation')
    DROP SECURITY POLICY [sec].[SP_Scorecard_Isolation];
EXEC(N'
CREATE SECURITY POLICY [sec].[SP_Scorecard_Isolation]
    ADD FILTER PREDICATE [sec].[fn_TenantAccessPredicate]([OrgUnitId]) ON [bsc].[Scorecard]
    WITH (STATE = ON);
');

IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'SP_KPITarget_Isolation')
    DROP SECURITY POLICY [sec].[SP_KPITarget_Isolation];
EXEC(N'
CREATE SECURITY POLICY [sec].[SP_KPITarget_Isolation]
    ADD FILTER PREDICATE [sec].[fn_TenantAccessPredicate]([OrgUnitId]) ON [bsc].[KPITarget]
    WITH (STATE = ON);
');

/* SECTION 8 — WORKFLOW & APPROVAL */
IF OBJECT_ID(N'sec.WorkflowDefinition', N'U') IS NULL
CREATE TABLE [sec].[WorkflowDefinition] (
    [WorkflowDefinitionId] uniqueidentifier NOT NULL CONSTRAINT [DF_WD_Id] DEFAULT (NEWSEQUENTIALID()),
    [WorkflowName] nvarchar(100) NOT NULL,
    [EntityType]   nvarchar(50) NOT NULL,
    CONSTRAINT [PK_WorkflowDefinition] PRIMARY KEY CLUSTERED ([WorkflowDefinitionId]),
    CONSTRAINT [UQ_WorkflowDefinition] UNIQUE ([WorkflowName])
);

IF OBJECT_ID(N'sec.WorkflowStep', N'U') IS NULL
CREATE TABLE [sec].[WorkflowStep] (
    [WorkflowStepId] uniqueidentifier NOT NULL CONSTRAINT [DF_WS_Id] DEFAULT (NEWSEQUENTIALID()),
    [WorkflowDefinitionId] uniqueidentifier NOT NULL,
    [StepOrder] int NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    [RequireSeparationOfDuties] bit NOT NULL CONSTRAINT [DF_WS_SoD] DEFAULT (0),
    CONSTRAINT [PK_WorkflowStep] PRIMARY KEY CLUSTERED ([WorkflowStepId]),
    CONSTRAINT [FK_WS_Def] FOREIGN KEY ([WorkflowDefinitionId]) REFERENCES [sec].[WorkflowDefinition]([WorkflowDefinitionId]),
    CONSTRAINT [FK_WS_Role] FOREIGN KEY ([RoleId]) REFERENCES [sec].[Role]([RoleId])
);

IF OBJECT_ID(N'sec.WorkflowInstance', N'U') IS NULL
CREATE TABLE [sec].[WorkflowInstance] (
    [WorkflowInstanceId] uniqueidentifier NOT NULL CONSTRAINT [DF_WI_Id] DEFAULT (NEWSEQUENTIALID()),
    [WorkflowDefinitionId] uniqueidentifier NOT NULL,
    [EntityType] nvarchar(50) NOT NULL,
    [EntityId] uniqueidentifier NOT NULL,
    [CurrentStepOrder] int NOT NULL CONSTRAINT [DF_WI_Step] DEFAULT 1,
    [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_WI_Status] DEFAULT (N'Pending'),
    [CreatedAt] datetime2(7) NOT NULL CONSTRAINT [DF_WI_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_WorkflowInstance] PRIMARY KEY CLUSTERED ([WorkflowInstanceId]),
    CONSTRAINT [FK_WI_Def] FOREIGN KEY ([WorkflowDefinitionId]) REFERENCES [sec].[WorkflowDefinition]([WorkflowDefinitionId]),
    CONSTRAINT [CK_WI_Status] CHECK ([Status] IN (N'Pending',N'Approved',N'Rejected',N'Cancelled'))
);

IF OBJECT_ID(N'sec.Approval', N'U') IS NULL
CREATE TABLE [sec].[Approval] (
    [ApprovalId] uniqueidentifier NOT NULL CONSTRAINT [DF_Ap_Id] DEFAULT (NEWSEQUENTIALID()),
    [WorkflowInstanceId] uniqueidentifier NOT NULL,
    [ApproverUserId] uniqueidentifier NOT NULL,
    [Decision] nvarchar(20) NOT NULL,
    [Comment] nvarchar(2000) NULL,
    [DecidedAt] datetime2(7) NOT NULL CONSTRAINT [DF_Ap_Decided] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Approval] PRIMARY KEY CLUSTERED ([ApprovalId]),
    CONSTRAINT [FK_Ap_Instance] FOREIGN KEY ([WorkflowInstanceId]) REFERENCES [sec].[WorkflowInstance]([WorkflowInstanceId]),
    CONSTRAINT [FK_Ap_User] FOREIGN KEY ([ApproverUserId]) REFERENCES [sec].[AppUser]([UserId]),
    CONSTRAINT [CK_Ap_Decision] CHECK ([Decision] IN (N'Approved',N'Rejected'))
);

/* SECTION 9 — AUDIT + TEMPORAL */
IF OBJECT_ID(N'audit.AuditLog', N'U') IS NULL
CREATE TABLE [audit].[AuditLog] (
    [AuditLogId]   bigint IDENTITY(1,1) NOT NULL,
    [TableName]    nvarchar(200) NOT NULL,
    [RecordId]     nvarchar(100) NOT NULL,
    [Action]       nvarchar(20)  NOT NULL,
    [OldValue]     nvarchar(max) NULL,
    [NewValue]     nvarchar(max) NULL,
    [UserId]       uniqueidentifier NULL,
    [Timestamp]    datetime2(7) NOT NULL CONSTRAINT [DF_AL_Ts] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_AuditLog] PRIMARY KEY CLUSTERED ([AuditLogId])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLog_TableRecord' AND object_id = OBJECT_ID(N'audit.AuditLog'))
    CREATE NONCLUSTERED INDEX [IX_AuditLog_TableRecord] ON [audit].[AuditLog]([TableName],[RecordId],[Timestamp] DESC);

IF OBJECT_ID(N'bsc.KPITargetHistory', N'U') IS NULL
CREATE TABLE [bsc].[KPITargetHistory] (
    [KPITargetId]  uniqueidentifier NOT NULL,
    [KPIId]        uniqueidentifier NOT NULL,
    [OrgUnitId]    uniqueidentifier NOT NULL,
    [PeriodId]     uniqueidentifier NOT NULL,
    [TargetValue]  decimal(18,4) NOT NULL,
    [ThresholdGreen] decimal(18,4) NULL,
    [ThresholdAmber] decimal(18,4) NULL,
    [ThresholdRed]   decimal(18,4) NULL,
    [Weight]       decimal(5,2) NOT NULL,
    [CurrencyId]   uniqueidentifier NULL,
    [OriginalTargetValue] decimal(18,4) NULL,
    [ConvertedTargetValue] decimal(18,4) NULL,
    [ExchangeRateUsed] decimal(18,8) NULL,
    [RateDate]     date NULL,
    [CreatedAt]    datetime2(7) NOT NULL,
    [Status]       nvarchar(20) NOT NULL,
    [ValidFrom]    datetime2(7) NOT NULL,
    [ValidTo]      datetime2(7) NOT NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.periods p ON t.object_id = p.object_id WHERE t.name = N'KPITarget' AND t.schema_id = SCHEMA_ID(N'bsc'))
BEGIN
    ALTER TABLE [bsc].[KPITarget]
        ADD [SysStart] datetime2(7) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL
            CONSTRAINT [DF_KT_SysStart] DEFAULT (SYSUTCDATETIME()),
            [SysEnd]   datetime2(7) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL
            CONSTRAINT [DF_KT_SysEnd] DEFAULT (CONVERT(datetime2(7),'9999-12-31 23:59:59.9999999')),
            PERIOD FOR SYSTEM_TIME ([SysStart],[SysEnd]);
    ALTER TABLE [bsc].[KPITarget] SET (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [bsc].[KPITargetHistory]));
END;

/* SECTION 10 — ATTACHMENTS, ALERTS, LOCALIZATION, COMPETENCY */
IF OBJECT_ID(N'bsc.Attachment', N'U') IS NULL
CREATE TABLE [bsc].[Attachment] (
    [AttachmentId] uniqueidentifier NOT NULL CONSTRAINT [DF_Att_Id] DEFAULT (NEWSEQUENTIALID()),
    [EntityType]   nvarchar(50) NOT NULL,
    [EntityId]     uniqueidentifier NOT NULL,
    [FileName]     nvarchar(260) NOT NULL,
    [ContentType]  nvarchar(100) NULL,
    [FileSizeBytes] bigint NULL,
    [StoragePath]  nvarchar(1000) NOT NULL,
    [VersionNo]    int NOT NULL CONSTRAINT [DF_Att_Ver] DEFAULT (1),
    [UploadedBy]   uniqueidentifier NULL,
    [UploadedAt]   datetime2(7) NOT NULL CONSTRAINT [DF_Att_Uploaded] DEFAULT (SYSUTCDATETIME()),
    [IsActive]     bit NOT NULL CONSTRAINT [DF_Att_Active] DEFAULT (1),
    CONSTRAINT [PK_Attachment] PRIMARY KEY CLUSTERED ([AttachmentId])
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attachment_Entity' AND object_id = OBJECT_ID(N'bsc.Attachment'))
    CREATE NONCLUSTERED INDEX [IX_Attachment_Entity] ON [bsc].[Attachment]([EntityType],[EntityId]);

IF OBJECT_ID(N'bsc.AlertRule', N'U') IS NULL
CREATE TABLE [bsc].[AlertRule] (
    [AlertRuleId] uniqueidentifier NOT NULL CONSTRAINT [DF_AR_Id] DEFAULT (NEWSEQUENTIALID()),
    [RuleName]    nvarchar(200) NOT NULL,
    [EntityType]  nvarchar(50) NOT NULL,
    [ConditionExpression] nvarchar(2000) NOT NULL,
    [Severity]    nvarchar(20) NOT NULL CONSTRAINT [DF_AR_Sev] DEFAULT (N'Warning'),
    [IsActive]    bit NOT NULL CONSTRAINT [DF_AR_Active] DEFAULT (1),
    CONSTRAINT [PK_AlertRule] PRIMARY KEY CLUSTERED ([AlertRuleId])
);

IF OBJECT_ID(N'bsc.Notification', N'U') IS NULL
CREATE TABLE [bsc].[Notification] (
    [NotificationId] uniqueidentifier NOT NULL CONSTRAINT [DF_Notif_Id] DEFAULT (NEWSEQUENTIALID()),
    [AlertRuleId] uniqueidentifier NULL,
    [RecipientUserId] uniqueidentifier NOT NULL,
    [Subject]     nvarchar(300) NOT NULL,
    [Body]        nvarchar(max) NULL,
    [Status]      nvarchar(20) NOT NULL CONSTRAINT [DF_Notif_Status] DEFAULT (N'Pending'),
    [SentAt]      datetime2(7) NULL,
    [CreatedAt]   datetime2(7) NOT NULL CONSTRAINT [DF_Notif_Created] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Notification] PRIMARY KEY CLUSTERED ([NotificationId]),
    CONSTRAINT [FK_Notif_Rule] FOREIGN KEY ([AlertRuleId]) REFERENCES [bsc].[AlertRule]([AlertRuleId]),
    CONSTRAINT [FK_Notif_User] FOREIGN KEY ([RecipientUserId]) REFERENCES [sec].[AppUser]([UserId]),
    CONSTRAINT [CK_Notif_Status] CHECK ([Status] IN (N'Pending',N'Sent',N'Failed',N'Read'))
);

IF OBJECT_ID(N'bsc.Translation', N'U') IS NULL
CREATE TABLE [bsc].[Translation] (
    [TranslationId] uniqueidentifier NOT NULL CONSTRAINT [DF_Tr_Id] DEFAULT (NEWSEQUENTIALID()),
    [EntityType]  nvarchar(50) NOT NULL,
    [EntityId]    uniqueidentifier NOT NULL,
    [LanguageCode] char(5) NOT NULL,
    [FieldName]   nvarchar(100) NOT NULL,
    [TranslatedText] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_Translation] PRIMARY KEY CLUSTERED ([TranslationId]),
    CONSTRAINT [UQ_Translation] UNIQUE ([EntityType],[EntityId],[LanguageCode],[FieldName])
);

IF OBJECT_ID(N'bsc.Competency', N'U') IS NULL
CREATE TABLE [bsc].[Competency] (
    [CompetencyId] uniqueidentifier NOT NULL CONSTRAINT [DF_Comp_Id] DEFAULT (NEWSEQUENTIALID()),
    [CompetencyCode] nvarchar(30) NOT NULL,
    [CompetencyName] nvarchar(200) NOT NULL,
    [Description] nvarchar(1000) NULL,
    CONSTRAINT [PK_Competency] PRIMARY KEY CLUSTERED ([CompetencyId]),
    CONSTRAINT [UQ_Competency_Code] UNIQUE ([CompetencyCode])
);

IF OBJECT_ID(N'bsc.Assessment', N'U') IS NULL
CREATE TABLE [bsc].[Assessment] (
    [AssessmentId] uniqueidentifier NOT NULL CONSTRAINT [DF_Ass_Id] DEFAULT (NEWSEQUENTIALID()),
    [EmployeeId] uniqueidentifier NOT NULL,
    [PeriodId] uniqueidentifier NOT NULL,
    [AssessmentType] nvarchar(30) NOT NULL,
    [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_Ass_Status] DEFAULT (N'Draft'),
    CONSTRAINT [PK_Assessment] PRIMARY KEY CLUSTERED ([AssessmentId]),
    CONSTRAINT [FK_Ass_Emp] FOREIGN KEY ([EmployeeId]) REFERENCES [org].[Employee]([EmployeeId]),
    CONSTRAINT [FK_Ass_Period] FOREIGN KEY ([PeriodId]) REFERENCES [org].[Period]([PeriodId])
);

IF OBJECT_ID(N'bsc.AssessmentRating', N'U') IS NULL
CREATE TABLE [bsc].[AssessmentRating] (
    [AssessmentRatingId] uniqueidentifier NOT NULL CONSTRAINT [DF_AR2_Id] DEFAULT (NEWSEQUENTIALID()),
    [AssessmentId] uniqueidentifier NOT NULL,
    [CompetencyId] uniqueidentifier NOT NULL,
    [Rating] decimal(5,2) NOT NULL,
    [Comments] nvarchar(2000) NULL,
    CONSTRAINT [PK_AssessmentRating] PRIMARY KEY CLUSTERED ([AssessmentRatingId]),
    CONSTRAINT [FK_AR2_Ass] FOREIGN KEY ([AssessmentId]) REFERENCES [bsc].[Assessment]([AssessmentId]),
    CONSTRAINT [FK_AR2_Comp] FOREIGN KEY ([CompetencyId]) REFERENCES [bsc].[Competency]([CompetencyId])
);

IF OBJECT_ID(N'bsc.PIP', N'U') IS NULL
CREATE TABLE [bsc].[PIP] (
    [PIPId] uniqueidentifier NOT NULL CONSTRAINT [DF_PIP_Id] DEFAULT (NEWSEQUENTIALID()),
    [EmployeeId] uniqueidentifier NOT NULL,
    [StartDate] date NOT NULL,
    [EndDate] date NULL,
    [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_PIP_Status] DEFAULT (N'Active'),
    [Objectives] nvarchar(max) NULL,
    CONSTRAINT [PK_PIP] PRIMARY KEY CLUSTERED ([PIPId]),
    CONSTRAINT [FK_PIP_Emp] FOREIGN KEY ([EmployeeId]) REFERENCES [org].[Employee]([EmployeeId])
);

/* SECTION 11 — REPORTING VIEWS */
IF OBJECT_ID(N'rpt.vw_ScorecardFact', N'V') IS NOT NULL DROP VIEW [rpt].[vw_ScorecardFact];
EXEC(N'
CREATE VIEW [rpt].[vw_ScorecardFact] AS
SELECT
    sc.[ScorecardId],
    sc.[OrgUnitId],
    ou.[OrgUnitCode],
    ou.[OrgUnitName],
    sc.[PeriodId],
    p.[FiscalYear],
    p.[PeriodNo],
    p.[PeriodType],
    persp.[PerspectiveId],
    persp.[PerspectiveName],
    o.[ObjectiveId],
    o.[ObjectiveName],
    k.[KPIId],
    k.[KPIName],
    kt.[TargetValue],
    km.[ActualValue],
    km.[Variance],
    km.[AchievementPct],
    km.[RAGStatus],
    kt.[ThresholdGreen],
    kt.[ThresholdAmber],
    kt.[ThresholdRed],
    kt.[Weight],
    sc.[OverallScore],
    sc.[OverallRAG]
FROM [bsc].[Scorecard] sc
JOIN [org].[OrgUnit] ou       ON ou.[OrgUnitId] = sc.[OrgUnitId]
JOIN [org].[Period] p         ON p.[PeriodId] = sc.[PeriodId]
JOIN [bsc].[KPITarget] kt     ON kt.[OrgUnitId] = sc.[OrgUnitId] AND kt.[PeriodId] = sc.[PeriodId]
JOIN [bsc].[KPI] k            ON k.[KPIId] = kt.[KPIId]
JOIN [bsc].[Objective] o      ON o.[ObjectiveId] = k.[ObjectiveId]
JOIN [bsc].[Perspective] persp ON persp.[PerspectiveId] = o.[PerspectiveId]
LEFT JOIN [bsc].[KPIMeasurement] km
       ON km.[KPIId] = k.[KPIId] AND km.[OrgUnitId] = sc.[OrgUnitId] AND km.[PeriodId] = sc.[PeriodId];
');

IF OBJECT_ID(N'rpt.vw_StrategyMap', N'V') IS NOT NULL DROP VIEW [rpt].[vw_StrategyMap];
EXEC(N'
CREATE VIEW [rpt].[vw_StrategyMap] AS
SELECT
    o.[ObjectiveId],
    o.[ObjectiveName],
    o.[PerspectiveId],
    ol.[ToObjectiveId] AS [LinkedObjectiveId],
    ol.[LinkType],
    ol.[Weight],
    ol.[PosX],
    ol.[PosY]
FROM [bsc].[Objective] o
LEFT JOIN [bsc].[ObjectiveLink] ol ON ol.[FromObjectiveId] = o.[ObjectiveId];
');

/* SECTION 12 — PERFORMANCE INDEXES */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgUnit_Parent' AND object_id = OBJECT_ID(N'org.OrgUnit'))
    CREATE NONCLUSTERED INDEX [IX_OrgUnit_Parent] ON [org].[OrgUnit]([ParentOrgUnitId]) WHERE [ParentOrgUnitId] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgUnit_LegalEntity' AND object_id = OBJECT_ID(N'org.OrgUnit'))
    CREATE NONCLUSTERED INDEX [IX_OrgUnit_LegalEntity] ON [org].[OrgUnit]([LegalEntityId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPI_Objective' AND object_id = OBJECT_ID(N'bsc.KPI'))
    CREATE NONCLUSTERED INDEX [IX_KPI_Objective] ON [bsc].[KPI]([ObjectiveId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPITarget_OrgPeriod' AND object_id = OBJECT_ID(N'bsc.KPITarget'))
    CREATE NONCLUSTERED INDEX [IX_KPITarget_OrgPeriod] ON [bsc].[KPITarget]([OrgUnitId],[PeriodId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPIMeasurement_OrgPeriod' AND object_id = OBJECT_ID(N'bsc.KPIMeasurement'))
    CREATE NONCLUSTERED INDEX [IX_KPIMeasurement_OrgPeriod] ON [bsc].[KPIMeasurement]([OrgUnitId],[PeriodId]) INCLUDE ([KPIId],[ActualValue],[AchievementPct],[RAGStatus]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_Branch' AND object_id = OBJECT_ID(N'org.Employee'))
    CREATE NONCLUSTERED INDEX [IX_Employee_Branch] ON [org].[Employee]([BranchId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_Dept' AND object_id = OBJECT_ID(N'org.Employee'))
    CREATE NONCLUSTERED INDEX [IX_Employee_Dept] ON [org].[Employee]([DepartmentId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CascadeLineage_KPI' AND object_id = OBJECT_ID(N'bsc.CascadeLineage'))
    CREATE NONCLUSTERED INDEX [IX_CascadeLineage_KPI] ON [bsc].[CascadeLineage]([ChildKPIId],[PeriodId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardLine_Org' AND object_id = OBJECT_ID(N'bsc.ScorecardLine'))
    CREATE NONCLUSTERED INDEX [IX_ScorecardLine_Org] ON [bsc].[ScorecardLine]([OrgUnitId],[LineType]);
