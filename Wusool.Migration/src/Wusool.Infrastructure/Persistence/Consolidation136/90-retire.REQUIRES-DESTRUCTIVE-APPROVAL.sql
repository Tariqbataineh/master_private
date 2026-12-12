-- Generated SQL; not automatically executed. Stage: source retirement.
IF DB_NAME()<>N'Wusool_Dev' OR CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))<>N'DESKTOP-D59CRII' OR SERVERPROPERTY('InstanceName') IS NOT NULL
 THROW 51136,N'Wrong target: original Wusool_Dev only',1;
IF @@TRANCOUNT=0 THROW 51136,N'Explicit deployment transaction required',1;
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.BackupVerified')),0)<>1
 OR ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.MaintenanceActive')),0)<>1
 OR NULLIF(CONVERT(nvarchar(200),SESSION_CONTEXT(N'Wusool136.ApprovalReference')),N'') IS NULL
 THROW 51136,N'Backup/recovery, maintenance and approval gates required',1;
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.DestructiveApproved')),0)<>1
 OR ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.ApplicationVerified')),0)<>1
 THROW 51136,N'Separate destructive approval and verified application cutover required',1;
IF NOT EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'Wusool.Architecture136' AND CONVERT(nvarchar(100),value)=N'compatibility-ready') THROW 51136,N'Application schema cutover missing',1;
-- Reconciliation must be captured before enabling writers; later authorized deltas need their own reviewed ledger.
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.ReconciliationVerified')),0)<>1 THROW 51136,N'Reconciliation evidence missing',1;
DROP TABLE dbo.[InterviewSupport];
DROP TABLE dbo.[BookingSupportNeeds];
DROP TABLE dbo.[ServiceCategories];
DROP TABLE dbo.[AccessibilityFeatures];
DROP TABLE dbo.[TicketServiceTranslations];
DROP TABLE dbo.[ServiceTranslations];
DROP TABLE dbo.[BranchTranslations];
DROP TABLE dbo.[OrganizationTranslations];
DROP TABLE dbo.[SubscriptionEntitlements];
DROP TABLE dbo.[BookingProposals];
DROP TABLE dbo.[UserCareerProfiles];
DROP TABLE dbo.[AdminNotifications];
DROP TABLE dbo.[UserNotifications];
DROP TABLE dbo.[UserSavedPlaces];
DROP TABLE dbo.[TicketServiceFavorites];
DROP TABLE dbo.[ServiceFavorites];
DROP TABLE dbo.[OrganizationFavorites];
DROP TABLE dbo.[TicketServiceClosedDates];
DROP TABLE dbo.[TicketServiceSpecialHours];
DROP TABLE dbo.[TicketServiceWeeklyHours];
IF (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)<>136 THROW 51136,N'Unexpected final physical table count',1;

