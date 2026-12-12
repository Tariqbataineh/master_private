SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Deploy the readiness interceptor that accepts the merged schema before applying this script.
BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.ClosedDates', N'U') IS NULL
        OR OBJECT_ID(N'dbo.SpecialHours', N'U') IS NULL
        OR OBJECT_ID(N'dbo.ScheduleExceptions') IS NOT NULL
        THROW 51095, 'Unexpected schedule schema. No changes applied.', 1;

    IF EXISTS (
        SELECT 1 FROM sys.database_permissions
        WHERE class = 1 AND major_id IN (OBJECT_ID(N'dbo.ClosedDates'), OBJECT_ID(N'dbo.SpecialHours'))
    )
        THROW 51095, 'Review object-level permissions before changing the schedule schema.', 1;

    DECLARE @closureCount bigint, @specialCount bigint;
    SELECT @specialCount = COUNT_BIG(*) FROM dbo.SpecialHours WITH (TABLOCKX, HOLDLOCK);
    SELECT @closureCount = COUNT_BIG(*) FROM dbo.ClosedDates WITH (TABLOCKX, HOLDLOCK);

    EXEC sys.sp_rename N'dbo.SpecialHours', N'ScheduleExceptions';
    EXEC(N'
        ALTER TABLE dbo.ScheduleExceptions
            ADD IsCalendarClosure bit NOT NULL
            CONSTRAINT DF_ScheduleExceptions_IsCalendarClosure DEFAULT (0);
    ');
    EXEC(N'
        ALTER TABLE dbo.ScheduleExceptions
            ADD CONSTRAINT CK_ScheduleExceptions_Closure CHECK (IsCalendarClosure = 0 OR IsClosed = 1);
        DROP INDEX IX_SpecialHours_ScheduleId_Date ON dbo.ScheduleExceptions;
        CREATE UNIQUE INDEX IX_ScheduleExceptions_ScheduleId_Date_Kind
            ON dbo.ScheduleExceptions (ScheduleId, [Date], IsCalendarClosure);
    ');

    EXEC(N'
        INSERT dbo.ScheduleExceptions (Id, ScheduleId, [Date], IsClosed, Note, IsCalendarClosure)
        SELECT NEWID(), ScheduleId, [Date], 1, N'''', 1 FROM dbo.ClosedDates;
        DROP TABLE dbo.ClosedDates;
    ');

    EXEC(N'CREATE VIEW dbo.SpecialHours AS
        SELECT Id, ScheduleId, [Date], IsClosed, Note
        FROM dbo.ScheduleExceptions WHERE IsCalendarClosure = 0;');
    EXEC(N'CREATE VIEW dbo.ClosedDates AS
        SELECT ScheduleId, [Date] FROM dbo.ScheduleExceptions WHERE IsCalendarClosure = 1;');

    EXEC(N'CREATE TRIGGER dbo.TR_SpecialHours_Insert ON dbo.SpecialHours
        INSTEAD OF INSERT AS
        BEGIN
            SET NOCOUNT ON;
            INSERT dbo.ScheduleExceptions (Id, ScheduleId, [Date], IsClosed, Note, IsCalendarClosure)
            SELECT Id, ScheduleId, [Date], IsClosed, Note, 0 FROM inserted;
        END;');
    EXEC(N'CREATE TRIGGER dbo.TR_ClosedDates_Insert ON dbo.ClosedDates
        INSTEAD OF INSERT AS
        BEGIN
            SET NOCOUNT ON;
            INSERT dbo.ScheduleExceptions (Id, ScheduleId, [Date], IsClosed, Note, IsCalendarClosure)
            SELECT NEWID(), ScheduleId, [Date], 1, N'''', 1 FROM inserted;
        END;');

    -- Preserve append-only behavior for the two public database objects.
    EXEC(N'CREATE TRIGGER dbo.TR_SpecialHours_Immutable ON dbo.SpecialHours
        INSTEAD OF UPDATE, DELETE AS THROW 51095, ''Schedule exceptions are append-only.'', 1;');
    EXEC(N'CREATE TRIGGER dbo.TR_ClosedDates_Immutable ON dbo.ClosedDates
        INSTEAD OF UPDATE, DELETE AS THROW 51095, ''Schedule closures are append-only.'', 1;');

    EXEC sys.sp_executesql N'
        IF (SELECT COUNT_BIG(*) FROM dbo.SpecialHours) <> @special
            OR (SELECT COUNT_BIG(*) FROM dbo.ClosedDates) <> @closed
            THROW 51095, ''Schedule reconciliation failed.'', 1;',
        N'@special bigint, @closed bigint', @specialCount, @closureCount;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
