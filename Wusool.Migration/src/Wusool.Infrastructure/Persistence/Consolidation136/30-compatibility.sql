-- Compatibility stage RETIRED (2026-12-04): the typed views, INSTEAD OF triggers and usp136 procedures it used to create no longer exist;
-- the application maps the canonical tables directly (TPH / table splitting). Only the deployment gates are kept so the historic
-- migration 20261105145957_Consolidation136ExpandAndReconcile still generates.
IF DB_NAME()<>N'Wusool_Dev' OR CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))<>N'DESKTOP-D59CRII' OR SERVERPROPERTY('InstanceName') IS NOT NULL
 THROW 51136,N'Wrong target: original Wusool_Dev only',1;
IF @@TRANCOUNT=0 THROW 51136,N'Explicit deployment transaction required',1;
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.BackupVerified')),0)<>1
 OR ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.MaintenanceActive')),0)<>1
 OR NULLIF(CONVERT(nvarchar(200),SESSION_CONTEXT(N'Wusool136.ApprovalReference')),N'') IS NULL
 THROW 51136,N'Backup/recovery, maintenance and approval gates required',1;
