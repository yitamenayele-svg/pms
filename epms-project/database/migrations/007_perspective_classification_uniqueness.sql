-- 007: Perspective-Based Objective and KPI Classification & Duplicate Prevention
-- Idempotent, GO-free SQL Server migration for DatabaseMigrator.
-- Adds explicit PerspectiveId columns to dbo.KPI and dbo.ObjectiveCascadingLink,
-- backfills existing rows from dbo.StrategicObjective, adds foreign keys, enforces
-- perspective-scoped uniqueness on codes & titles, and enforces perspective
-- preservation across cascading links via trigger.

-- 1. Add PerspectiveId columns if missing
IF COL_LENGTH(N'dbo.KPI', N'PerspectiveId') IS NULL
    ALTER TABLE [dbo].[KPI] ADD [PerspectiveId] UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'PerspectiveId') IS NULL
    ALTER TABLE [dbo].[ObjectiveCascadingLink] ADD [PerspectiveId] UNIQUEIDENTIFIER NULL;

-- 2. Backfill PerspectiveId from parent StrategicObjective
IF COL_LENGTH(N'dbo.KPI', N'PerspectiveId') IS NOT NULL
BEGIN
    UPDATE k
       SET k.[PerspectiveId] = o.[PerspectiveId]
      FROM [dbo].[KPI] k
      INNER JOIN [dbo].[StrategicObjective] o ON o.[ObjectiveId] = k.[ObjectiveId]
     WHERE k.[PerspectiveId] IS NULL OR k.[PerspectiveId] <> o.[PerspectiveId];
END;

IF COL_LENGTH(N'dbo.ObjectiveCascadingLink', N'PerspectiveId') IS NOT NULL
BEGIN
    UPDATE l
       SET l.[PerspectiveId] = po.[PerspectiveId]
      FROM [dbo].[ObjectiveCascadingLink] l
      INNER JOIN [dbo].[StrategicObjective] po ON po.[ObjectiveId] = l.[ParentObjectiveId]
     WHERE l.[PerspectiveId] IS NULL;
END;

-- 3. Add Foreign Keys enforcing valid Perspective references
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_KPI_Perspective')
    ALTER TABLE [dbo].[KPI]
        ADD CONSTRAINT [FK_KPI_Perspective]
        FOREIGN KEY ([PerspectiveId]) REFERENCES [dbo].[Perspective]([PerspectiveId]);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CascadeLink_Perspective')
    ALTER TABLE [dbo].[ObjectiveCascadingLink]
        ADD CONSTRAINT [FK_CascadeLink_Perspective]
        FOREIGN KEY ([PerspectiveId]) REFERENCES [dbo].[Perspective]([PerspectiveId]);

-- 4. Performance indexes for perspective-filtered lookups
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KPI_Perspective_Objective' AND object_id = OBJECT_ID(N'dbo.KPI'))
    CREATE NONCLUSTERED INDEX [IX_KPI_Perspective_Objective]
        ON [dbo].[KPI] ([PerspectiveId], [ObjectiveId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CascadeLink_Cycle_Perspective' AND object_id = OBJECT_ID(N'dbo.ObjectiveCascadingLink'))
    CREATE NONCLUSTERED INDEX [IX_CascadeLink_Cycle_Perspective]
        ON [dbo].[ObjectiveCascadingLink] ([CycleId], [PerspectiveId]);

-- 5. Duplicate-prevention UNIQUE indexes (scoped per Cycle + Perspective)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_StrategicObjective_Cycle_Persp_Code' AND object_id = OBJECT_ID(N'dbo.StrategicObjective'))
    AND NOT EXISTS (
        SELECT 1 FROM [dbo].[StrategicObjective]
         GROUP BY [CycleId], [PerspectiveId], [ObjectiveCode]
        HAVING COUNT(*) > 1
    )
    CREATE UNIQUE NONCLUSTERED INDEX [UX_StrategicObjective_Cycle_Persp_Code]
        ON [dbo].[StrategicObjective] ([CycleId], [PerspectiveId], [ObjectiveCode]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_StrategicObjective_Cycle_Persp_Title' AND object_id = OBJECT_ID(N'dbo.StrategicObjective'))
    AND NOT EXISTS (
        SELECT 1 FROM [dbo].[StrategicObjective]
         GROUP BY [CycleId], [PerspectiveId], [TitleEn]
        HAVING COUNT(*) > 1
    )
    CREATE UNIQUE NONCLUSTERED INDEX [UX_StrategicObjective_Cycle_Persp_Title]
        ON [dbo].[StrategicObjective] ([CycleId], [PerspectiveId], [TitleEn]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_KPI_Persp_Code' AND object_id = OBJECT_ID(N'dbo.KPI'))
    AND NOT EXISTS (
        SELECT 1 FROM [dbo].[KPI]
         WHERE [PerspectiveId] IS NOT NULL
         GROUP BY [PerspectiveId], [KpiCode]
        HAVING COUNT(*) > 1
    )
    CREATE UNIQUE NONCLUSTERED INDEX [UX_KPI_Persp_Code]
        ON [dbo].[KPI] ([PerspectiveId], [KpiCode])
        WHERE [PerspectiveId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_KPI_Persp_Name' AND object_id = OBJECT_ID(N'dbo.KPI'))
    AND NOT EXISTS (
        SELECT 1 FROM [dbo].[KPI]
         WHERE [PerspectiveId] IS NOT NULL
         GROUP BY [PerspectiveId], [NameEn]
        HAVING COUNT(*) > 1
    )
    CREATE UNIQUE NONCLUSTERED INDEX [UX_KPI_Persp_Name]
        ON [dbo].[KPI] ([PerspectiveId], [NameEn])
        WHERE [PerspectiveId] IS NOT NULL;

-- 6. Database-level trigger preventing cross-perspective cascading mismatches
IF OBJECT_ID(N'dbo.trg_ObjectiveCascadingLink_PerspectiveMatch', N'TR') IS NOT NULL
    DROP TRIGGER [dbo].[trg_ObjectiveCascadingLink_PerspectiveMatch];

EXEC(N'
CREATE TRIGGER [dbo].[trg_ObjectiveCascadingLink_PerspectiveMatch]
ON [dbo].[ObjectiveCascadingLink]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1
          FROM inserted i
          INNER JOIN [dbo].[StrategicObjective] po ON po.[ObjectiveId] = i.[ParentObjectiveId]
          INNER JOIN [dbo].[StrategicObjective] co ON co.[ObjectiveId] = i.[ChildObjectiveId]
         WHERE po.[PerspectiveId] <> co.[PerspectiveId]
            OR (i.[PerspectiveId] IS NOT NULL AND i.[PerspectiveId] <> po.[PerspectiveId])
    )
    BEGIN
        RAISERROR(N''ERR_PERSPECTIVE_MISMATCH: Parent and child objectives in a cascading link must belong to the same Balanced Scorecard Perspective.'', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF EXISTS (
        SELECT 1
          FROM inserted i
          INNER JOIN [dbo].[StrategicObjective] po ON po.[ObjectiveId] = i.[ParentObjectiveId]
          LEFT JOIN [dbo].[KPI] pk ON pk.[KpiId] = i.[ParentKpiId]
          LEFT JOIN [dbo].[KPI] ck ON ck.[KpiId] = i.[ChildKpiId]
         WHERE (pk.[KpiId] IS NOT NULL AND pk.[PerspectiveId] IS NOT NULL AND pk.[PerspectiveId] <> po.[PerspectiveId])
            OR (ck.[KpiId] IS NOT NULL AND ck.[PerspectiveId] IS NOT NULL AND ck.[PerspectiveId] <> po.[PerspectiveId])
    )
    BEGIN
        RAISERROR(N''ERR_PERSPECTIVE_MISMATCH: Cascaded KPIs must belong to the same Balanced Scorecard Perspective as their parent objective.'', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;
');
