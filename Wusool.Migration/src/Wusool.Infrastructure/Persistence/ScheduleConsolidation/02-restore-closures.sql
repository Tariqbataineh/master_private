SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.ClosedDates', N'V') IS NULL
        OR OBJECT_ID(N'dbo.SpecialHours', N'V') IS NULL
        OR OBJECT_ID(N'dbo.ScheduleExceptions', N'U') IS NULL
        THROW 51095, 'Unexpected schedule schema. No changes applied.', 1;

    DECLARE @closureCount bigint;
    SELECT @closureCount = COUNT_BIG(*)
    FROM dbo.ScheduleExceptions WITH (TABLOCKX, HOLDLOCK) WHERE IsCalendarClosure = 1;

    DROP VIEW dbo.ClosedDates;
    DROP VIEW dbo.SpecialHours;
    EXEC(N'CREATE TABLE dbo.ClosedDates (
        ScheduleId uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        CONSTRAINT PK_ClosedDates PRIMARY KEY (ScheduleId, [Date]),
        CONSTRAINT FK_ClosedDates_OperatingSchedules_ScheduleId
            FOREIGN KEY (ScheduleId) REFERENCES dbo.OperatingSchedules (Id)
    );');
    EXEC sys.sp_executesql N'
        INSERT dbo.ClosedDates (ScheduleId, [Date])
        SELECT ScheduleId, [Date] FROM dbo.ScheduleExceptions WHERE IsCalendarClosure = 1;
        IF (SELECT COUNT_BIG(*) FROM dbo.ClosedDates) <> @closed
            THROW 51095, ''Schedule rollback reconciliation failed.'', 1;',
        N'@closed bigint', @closureCount;

    DELETE dbo.ScheduleExceptions WHERE IsCalendarClosure = 1;
    DROP INDEX IX_ScheduleExceptions_ScheduleId_Date_Kind ON dbo.ScheduleExceptions;
    ALTER TABLE dbo.ScheduleExceptions
        DROP CONSTRAINT CK_ScheduleExceptions_Closure, DF_ScheduleExceptions_IsCalendarClosure;
    ALTER TABLE dbo.ScheduleExceptions DROP COLUMN IsCalendarClosure;
    EXEC sys.sp_rename N'dbo.ScheduleExceptions', N'SpecialHours';
    EXEC(N'CREATE UNIQUE INDEX IX_SpecialHours_ScheduleId_Date ON dbo.SpecialHours (ScheduleId, [Date]);');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
