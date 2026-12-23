-- 008: Phase 1 — Organizational Setup, Lifecycle History, Hierarchy Integrity & 7-Tier RBAC
-- Idempotent, GO-free SQL Server migration for DatabaseMigrator.
-- Additive only: no existing tables, columns, or modules are dropped.

-- 1. LegalEntity (Company Setup) profile columns
IF COL_LENGTH(N'dbo.LegalEntity', N'ReportingCurrencyCode') IS NULL
    ALTER TABLE [dbo].[LegalEntity] ADD [ReportingCurrencyCode] VARCHAR(10) NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'FiscalYearStartMonth') IS NULL
    ALTER TABLE [dbo].[LegalEntity] ADD [FiscalYearStartMonth] TINYINT NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'CalendarType') IS NULL
    ALTER TABLE [dbo].[LegalEntity] ADD [CalendarType] VARCHAR(8) NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'HeadquartersUnitId') IS NULL
    ALTER TABLE [dbo].[LegalEntity] ADD [HeadquartersUnitId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'ChiefExecutiveEmployeeId') IS NULL
    ALTER TABLE [dbo].[LegalEntity] ADD [ChiefExecutiveEmployeeId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.LegalEntity', N'Description') IS NULL
    ALTER TABLE [dbo].[LegalEntity] ADD [Description] NVARCHAR(500) NULL;

-- 2. Branch (HQ & Multi-Branch) leadership & classification columns
IF COL_LENGTH(N'dbo.Branch', N'ManagerEmployeeId') IS NULL
    ALTER TABLE [dbo].[Branch] ADD [ManagerEmployeeId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Branch', N'ExecutiveEmployeeId') IS NULL
    ALTER TABLE [dbo].[Branch] ADD [ExecutiveEmployeeId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.Branch', N'BranchType') IS NULL
    ALTER TABLE [dbo].[Branch] ADD [BranchType] VARCHAR(32) NULL;

-- 3. OrganizationalUnit configurable tier column
IF COL_LENGTH(N'dbo.OrganizationalUnit', N'UnitTier') IS NULL
    ALTER TABLE [dbo].[OrganizationalUnit] ADD [UnitTier] VARCHAR(32) NULL;

-- Backfill canonical UnitTier from existing LevelStage/UnitType where null
UPDATE [dbo].[OrganizationalUnit]
SET [UnitTier] = CASE
    WHEN [ParentUnitId] IS NULL OR UPPER(ISNULL([UnitType], '')) IN ('ENTERPRISE', 'COMPANY') THEN 'COMPANY'
    WHEN UPPER(ISNULL([UnitType], '')) IN ('DG', 'DG_OFFICE') THEN 'DG_OFFICE'
    WHEN UPPER(ISNULL([UnitType], '')) IN ('DDG', 'DDG_SECTOR', 'SECTOR') THEN 'DDG_SECTOR'
    WHEN UPPER(ISNULL([UnitType], '')) = 'BRANCH' THEN 'BRANCH'
    WHEN UPPER(ISNULL([UnitType], '')) IN ('DIRECTORATE', 'DIVISION') THEN 'DIRECTORATE'
    WHEN UPPER(ISNULL([UnitType], '')) IN ('DEPARTMENT', 'SECTION') THEN 'DEPARTMENT'
    WHEN UPPER(ISNULL([UnitType], '')) = 'TEAM' THEN 'TEAM'
    WHEN [LevelStage] <= 1 THEN 'COMPANY'
    WHEN [LevelStage] = 2 THEN 'BRANCH'
    WHEN [LevelStage] = 3 THEN 'DIRECTORATE'
    WHEN [LevelStage] = 4 THEN 'DEPARTMENT'
    ELSE 'TEAM'
END
WHERE [UnitTier] IS NULL;

-- 4. JobPosition configurable reporting tier columns
IF COL_LENGTH(N'dbo.JobPosition', N'TierCode') IS NULL
    ALTER TABLE [dbo].[JobPosition] ADD [TierCode] VARCHAR(32) NULL;
IF COL_LENGTH(N'dbo.JobPosition', N'TierRank') IS NULL
    ALTER TABLE [dbo].[JobPosition] ADD [TierRank] TINYINT NULL;
IF COL_LENGTH(N'dbo.JobPosition', N'ReportsToPositionId') IS NULL
    ALTER TABLE [dbo].[JobPosition] ADD [ReportsToPositionId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.JobPosition', N'MaxHeadcount') IS NULL
    ALTER TABLE [dbo].[JobPosition] ADD [MaxHeadcount] INT NULL;
IF COL_LENGTH(N'dbo.JobPosition', N'Responsibilities') IS NULL
    ALTER TABLE [dbo].[JobPosition] ADD [Responsibilities] NVARCHAR(1000) NULL;

-- 5. EmployeeAssignment position, acting flag & history closure reason
IF COL_LENGTH(N'dbo.EmployeeAssignment', N'JobPositionId') IS NULL
    ALTER TABLE [dbo].[EmployeeAssignment] ADD [JobPositionId] UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.EmployeeAssignment', N'IsActing') IS NULL
    ALTER TABLE [dbo].[EmployeeAssignment] ADD [IsActing] BIT NOT NULL CONSTRAINT [DF_EmployeeAssignment_IsActing] DEFAULT (0);
IF COL_LENGTH(N'dbo.EmployeeAssignment', N'EndedReason') IS NULL
    ALTER TABLE [dbo].[EmployeeAssignment] ADD [EndedReason] NVARCHAR(300) NULL;

-- 6. Referential & domain CHECK constraints (guarded idempotently)
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_OrganizationalUnit_NoSelfParent')
    ALTER TABLE [dbo].[OrganizationalUnit] WITH NOCHECK
    ADD CONSTRAINT [CK_OrganizationalUnit_NoSelfParent] CHECK ([ParentUnitId] IS NULL OR [ParentUnitId] <> [UnitId]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_JobPosition_NoSelfReportsTo')
    ALTER TABLE [dbo].[JobPosition] WITH NOCHECK
    ADD CONSTRAINT [CK_JobPosition_NoSelfReportsTo] CHECK ([ReportsToPositionId] IS NULL OR [ReportsToPositionId] <> [JobPositionId]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Employee_NoSelfSupervisor')
    ALTER TABLE [dbo].[Employee] WITH NOCHECK
    ADD CONSTRAINT [CK_Employee_NoSelfSupervisor] CHECK ([SupervisorEmployeeId] IS NULL OR [SupervisorEmployeeId] <> [EmployeeId]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_EmployeeAssignment_NoSelfSupervisor')
    ALTER TABLE [dbo].[EmployeeAssignment] WITH NOCHECK
    ADD CONSTRAINT [CK_EmployeeAssignment_NoSelfSupervisor] CHECK ([SupervisorId] IS NULL OR [SupervisorId] <> [EmployeeId]);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_EmployeeAssignment_DateRange')
    ALTER TABLE [dbo].[EmployeeAssignment] WITH NOCHECK
    ADD CONSTRAINT [CK_EmployeeAssignment_DateRange] CHECK ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]);

-- 7. Unique & filtered integrity indexes
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_EmployeeAssignment_OneActivePrimary' AND object_id = OBJECT_ID(N'dbo.EmployeeAssignment'))
    CREATE UNIQUE INDEX [UX_EmployeeAssignment_OneActivePrimary]
    ON [dbo].[EmployeeAssignment]([EmployeeId])
    WHERE [AssignmentType] = 'PRIMARY' AND [EffectiveTo] IS NULL;

-- 8. Performance indexes sized for 8,000+ employees & multi-branch queries
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_PrimaryUnit_Status' AND object_id = OBJECT_ID(N'dbo.Employee'))
    CREATE INDEX [IX_Employee_PrimaryUnit_Status]
    ON [dbo].[Employee]([PrimaryUnitId], [EmploymentStatus])
    INCLUDE ([HrExternalId], [FullNameEn], [JobPositionId], [SupervisorEmployeeId], [BranchId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_Supervisor' AND object_id = OBJECT_ID(N'dbo.Employee'))
    CREATE INDEX [IX_Employee_Supervisor]
    ON [dbo].[Employee]([SupervisorEmployeeId])
    WHERE [SupervisorEmployeeId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employee_Branch_Status' AND object_id = OBJECT_ID(N'dbo.Employee'))
    CREATE INDEX [IX_Employee_Branch_Status]
    ON [dbo].[Employee]([BranchId], [EmploymentStatus])
    WHERE [BranchId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EmployeeAssignment_Employee_Active' AND object_id = OBJECT_ID(N'dbo.EmployeeAssignment'))
    CREATE INDEX [IX_EmployeeAssignment_Employee_Active]
    ON [dbo].[EmployeeAssignment]([EmployeeId], [EffectiveTo], [AssignmentType])
    INCLUDE ([UnitId], [JobPositionId], [SupervisorId], [EffectiveFrom], [IsActing]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EmployeeAssignment_Unit_Active' AND object_id = OBJECT_ID(N'dbo.EmployeeAssignment'))
    CREATE INDEX [IX_EmployeeAssignment_Unit_Active]
    ON [dbo].[EmployeeAssignment]([UnitId], [EffectiveTo])
    INCLUDE ([EmployeeId], [AssignmentType], [SupervisorId], [IsActing]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EmployeeAssignment_Supervisor_Active' AND object_id = OBJECT_ID(N'dbo.EmployeeAssignment'))
    CREATE INDEX [IX_EmployeeAssignment_Supervisor_Active]
    ON [dbo].[EmployeeAssignment]([SupervisorId], [EffectiveTo])
    WHERE [SupervisorId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgUnit_Parent_Active' AND object_id = OBJECT_ID(N'dbo.OrganizationalUnit'))
    CREATE INDEX [IX_OrgUnit_Parent_Active]
    ON [dbo].[OrganizationalUnit]([ParentUnitId], [IsActive])
    INCLUDE ([UnitCode], [NameEn], [UnitTier], [LevelStage], [BranchId], [HierarchyPathText]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgUnit_Branch_Active' AND object_id = OBJECT_ID(N'dbo.OrganizationalUnit'))
    CREATE INDEX [IX_OrgUnit_Branch_Active]
    ON [dbo].[OrganizationalUnit]([BranchId], [IsActive])
    WHERE [BranchId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgClosure_Ancestor_Depth' AND object_id = OBJECT_ID(N'dbo.OrgClosureNode'))
    CREATE INDEX [IX_OrgClosure_Ancestor_Depth]
    ON [dbo].[OrgClosureNode]([AncestorUnitId], [Depth])
    INCLUDE ([DescendantUnitId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrgChangeEvent_Entity_Date' AND object_id = OBJECT_ID(N'dbo.OrganizationalChangeEvent'))
    CREATE INDEX [IX_OrgChangeEvent_Entity_Date]
    ON [dbo].[OrganizationalChangeEvent]([EmployeeId], [UnitId], [CreatedAtUtc] DESC);
