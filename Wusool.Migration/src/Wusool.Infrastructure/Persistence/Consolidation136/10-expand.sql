-- Generated SQL; not automatically executed. Stage: expand.
IF DB_NAME()<>N'Wusool_Dev' OR CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))<>N'DESKTOP-D59CRII' OR SERVERPROPERTY('InstanceName') IS NOT NULL
 THROW 51136,N'Wrong target: original Wusool_Dev only',1;
IF @@TRANCOUNT=0 THROW 51136,N'Explicit deployment transaction required',1;
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.BackupVerified')),0)<>1
 OR ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.MaintenanceActive')),0)<>1
 OR NULLIF(CONVERT(nvarchar(200),SESSION_CONTEXT(N'Wusool136.ApprovalReference')),N'') IS NULL
 THROW 51136,N'Backup/recovery, maintenance and approval gates required',1;

IF (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory)<>22 THROW 51136,N'Apply and verify the two approved pending migrations first',1;
IF (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)<>151 THROW 51136,N'Expected unchanged 151-table source feature baseline',1;
IF OBJECT_ID(N'dbo.SavedItems') IS NOT NULL THROW 51136,N'Unexpected existing SavedItems',1;
CREATE TABLE dbo.[SavedItems] (
 [Id] uniqueidentifier NOT NULL,
 [UserId] nvarchar(450) NOT NULL,
 [Kind] varchar(20) NOT NULL,
 [OrganizationId] uniqueidentifier NULL,
 [CatalogServiceId] uniqueidentifier NULL,
 [TicketServiceId] uniqueidentifier NULL,
 [BranchId] uniqueidentifier NULL,
 [LegacyId] uniqueidentifier NULL,
 [LegacyVersion] uniqueidentifier NULL,
 [Version] uniqueidentifier NOT NULL,
 [CreatedAt] datetimeoffset(7) NULL,
 [UpdatedAt] datetimeoffset(7) NULL,
 [TargetId] AS COALESCE([OrganizationId],[CatalogServiceId],[TicketServiceId],[BranchId]) PERSISTED NOT NULL,
 [MigratedFromLegacy] bit NOT NULL,
 CONSTRAINT [PK_SavedItems] PRIMARY KEY CLUSTERED ([Id]),
 CONSTRAINT [CK_SavedItems_136_1] CHECK (([Kind]='organization' AND [OrganizationId] IS NOT NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NULL) OR ([Kind]='catalog-service' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NOT NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NULL) OR ([Kind]='service' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NOT NULL AND [BranchId] IS NULL) OR ([Kind]='branch' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NOT NULL)),
 CONSTRAINT [CK_SavedItems_136_2] CHECK (([MigratedFromLegacy]=0 AND [LegacyId] IS NULL AND [LegacyVersion] IS NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL) OR ([MigratedFromLegacy]=1 AND [Kind]='branch' AND [LegacyId] IS NULL AND [LegacyVersion] IS NULL AND [CreatedAt] IS NULL AND [UpdatedAt] IS NULL) OR ([MigratedFromLegacy]=1 AND [Kind]<>'branch' AND [LegacyId] IS NOT NULL AND [LegacyVersion] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL))
);
IF OBJECT_ID(N'dbo.PersonalNotifications') IS NOT NULL THROW 51136,N'Unexpected existing PersonalNotifications',1;
CREATE TABLE dbo.[PersonalNotifications] (
 [SourceKind] varchar(8) NOT NULL,
 [Id] uniqueidentifier NOT NULL,
 [RecipientUserId] nvarchar(450) NOT NULL,
 [Title] nvarchar(500) NOT NULL,
 [Message] nvarchar(max) NOT NULL,
 [ReadAt] datetimeoffset(7) NULL,
 [ResourceType] nvarchar(100) NULL,
 [ResourceReference] nvarchar(500) NULL,
 [Version] uniqueidentifier NOT NULL,
 [CreatedAt] datetimeoffset(7) NOT NULL,
 [UpdatedAt] datetimeoffset(7) NULL,
 [BookingReference] nvarchar(200) NULL,
 CONSTRAINT [PK_PersonalNotifications] PRIMARY KEY CLUSTERED ([SourceKind],[Id]),
 CONSTRAINT [CK_PersonalNotifications_136_1] CHECK (([SourceKind]='user' AND [ResourceType] IS NULL AND [ResourceReference] IS NULL AND [UpdatedAt] IS NULL) OR ([SourceKind]='admin' AND [BookingReference] IS NULL AND [UpdatedAt] IS NOT NULL))
);
IF OBJECT_ID(N'dbo.CatalogTerms') IS NOT NULL THROW 51136,N'Unexpected existing CatalogTerms',1;
CREATE TABLE dbo.[CatalogTerms] (
 [Namespace] varchar(24) NOT NULL,
 [Id] uniqueidentifier NOT NULL,
 [Code] nvarchar(100) NOT NULL,
 [Name] nvarchar(500) NOT NULL,
 [Description] nvarchar(max) NULL,
 [Version] uniqueidentifier NOT NULL,
 [CreatedAt] datetimeoffset(7) NOT NULL,
 [UpdatedAt] datetimeoffset(7) NOT NULL,
 [ParentId] uniqueidentifier NULL,
 CONSTRAINT [PK_CatalogTerms] PRIMARY KEY CLUSTERED ([Namespace],[Id]),
 CONSTRAINT [CK_CatalogTerms_136_1] CHECK ([Namespace] IN ('accessibility-feature','service-category')),
 CONSTRAINT [CK_CatalogTerms_136_2] CHECK ([Namespace]<>'accessibility-feature' OR [ParentId] IS NULL),
 CONSTRAINT [CK_CatalogTerms_136_3] CHECK ([Namespace]<>'accessibility-feature' OR ([Id] IS NOT NULL AND [Code] IS NOT NULL AND [Name] IS NOT NULL AND [Version] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL)),
 CONSTRAINT [CK_CatalogTerms_136_4] CHECK ([Namespace]<>'service-category' OR ([Id] IS NOT NULL AND [Code] IS NOT NULL AND [Name] IS NOT NULL AND [Version] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL))
);
IF OBJECT_ID(N'dbo.LocalizedTexts') IS NOT NULL THROW 51136,N'Unexpected existing LocalizedTexts',1;
CREATE TABLE dbo.[LocalizedTexts] (
 [Id] uniqueidentifier NOT NULL,
 [ResourceKind] varchar(20) NOT NULL,
 [LegacyId] uniqueidentifier NOT NULL,
 [OrganizationId] uniqueidentifier NOT NULL,
 [BranchId] uniqueidentifier NULL,
 [CatalogServiceId] uniqueidentifier NULL,
 [TicketServiceId] uniqueidentifier NULL,
 [TargetId] AS COALESCE([TicketServiceId],[CatalogServiceId],[BranchId],[OrganizationId]) PERSISTED NOT NULL,
 [Language] nvarchar(100) NOT NULL,
 [Name] nvarchar(500) NOT NULL,
 [Description] nvarchar(max) NULL,
 [Instructions] nvarchar(max) NULL,
 [Version] uniqueidentifier NOT NULL,
 [CreatedAt] datetimeoffset(7) NOT NULL,
 [UpdatedAt] datetimeoffset(7) NOT NULL,
 CONSTRAINT [PK_LocalizedTexts] PRIMARY KEY CLUSTERED ([Id]),
 CONSTRAINT [CK_LocalizedTexts_136_1] CHECK (([ResourceKind]='organization' AND [BranchId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [Instructions] IS NULL) OR ([ResourceKind]='branch' AND [BranchId] IS NOT NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [Instructions] IS NULL) OR ([ResourceKind]='catalog-service' AND [BranchId] IS NULL AND [CatalogServiceId] IS NOT NULL AND [TicketServiceId] IS NULL) OR ([ResourceKind]='ticket-service' AND [BranchId] IS NOT NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NOT NULL)),
 CONSTRAINT [CK_LocalizedTexts_136_2] CHECK ([ResourceKind]<>'organization' OR ([LegacyId] IS NOT NULL AND [OrganizationId] IS NOT NULL AND [Language] IS NOT NULL AND [Name] IS NOT NULL AND [Version] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL)),
 CONSTRAINT [CK_LocalizedTexts_136_3] CHECK ([ResourceKind]<>'branch' OR ([LegacyId] IS NOT NULL AND [BranchId] IS NOT NULL AND [Language] IS NOT NULL AND [Name] IS NOT NULL AND [Version] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL)),
 CONSTRAINT [CK_LocalizedTexts_136_4] CHECK ([ResourceKind]<>'catalog-service' OR ([LegacyId] IS NOT NULL AND [CatalogServiceId] IS NOT NULL AND [Language] IS NOT NULL AND [Name] IS NOT NULL AND [Version] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL)),
 CONSTRAINT [CK_LocalizedTexts_136_5] CHECK ([ResourceKind]<>'ticket-service' OR ([LegacyId] IS NOT NULL AND [TicketServiceId] IS NOT NULL AND [Language] IS NOT NULL AND [Name] IS NOT NULL AND [Version] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL))
);
IF OBJECT_ID(N'dbo.AccommodationNeeds') IS NOT NULL THROW 51136,N'Unexpected existing AccommodationNeeds',1;
CREATE TABLE dbo.[AccommodationNeeds] (
 [ScopeKind] varchar(12) NOT NULL,
 [Id] uniqueidentifier NOT NULL,
 [NeedKind] nvarchar(100) NOT NULL,
 [Version] uniqueidentifier NOT NULL,
 [CreatedAt] datetimeoffset(7) NOT NULL,
 [UpdatedAt] datetimeoffset(7) NOT NULL,
 [BookingId] uniqueidentifier NULL,
 [InterviewId] uniqueidentifier NULL,
 CONSTRAINT [PK_AccommodationNeeds] PRIMARY KEY CLUSTERED ([ScopeKind],[Id]),
 CONSTRAINT [CK_AccommodationNeeds_136_1] CHECK (([ScopeKind]='booking' AND [BookingId] IS NOT NULL AND [InterviewId] IS NULL) OR ([ScopeKind]='interview' AND [BookingId] IS NULL AND [InterviewId] IS NOT NULL))
);
ALTER TABLE dbo.[Bookings] ADD [ProposalPresent] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalBranchId] uniqueidentifier NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalOrganizationId] uniqueidentifier NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalServiceId] uniqueidentifier NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalDate] date NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalTime] nvarchar(5) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalRequiresAssistant] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalReason] nvarchar(1000) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalCreatedAt] datetimeoffset(7) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Bookings] ADD [ProposalExpiresAt] datetimeoffset(7) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[BranchFacilities] ADD [FeatureNamespace] varchar(24) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[CatalogServices] ADD [CategoryNamespace] varchar(24) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementPresent] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementBranches] int NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementOrganizationUsers] int NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementAiAnalysesPerMonth] int NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementServiceManagement] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementBookingManagement] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementQueueManagement] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementAccessibilityEvidence] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementReporting] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[Subscriptions] ADD [EntitlementAuditHistory] bit NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[TicketServices] ADD [CategoryNamespace] varchar(24) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [City] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [EducationLevel] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [University] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [Major] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [GraduationYear] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [Gpa] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [EmploymentStatus] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [YearsExperience] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [Skills] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [LinkedinUrl] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [PortfolioUrl] nvarchar(max) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [ProfessionalSummary] nvarchar(4000) NULL; -- nullable-first; finalized after verified backfill
ALTER TABLE dbo.[UserProfiles] ADD [CareerPresent] bit NULL; -- nullable-first; finalized after verified backfill
CREATE UNIQUE NONCLUSTERED INDEX [UX_SavedItems_User_Kind_Target] ON dbo.[SavedItems] ([UserId],[Kind],[TargetId]);
CREATE UNIQUE NONCLUSTERED INDEX [UX_SavedItems_Kind_Legacy] ON dbo.[SavedItems] ([Kind],[LegacyId]) WHERE [LegacyId] IS NOT NULL;
CREATE NONCLUSTERED INDEX [IX_SavedItems_OrganizationId] ON dbo.[SavedItems] ([OrganizationId]) WHERE [OrganizationId] IS NOT NULL;
CREATE NONCLUSTERED INDEX [IX_SavedItems_CatalogServiceId] ON dbo.[SavedItems] ([CatalogServiceId]) WHERE [CatalogServiceId] IS NOT NULL;
CREATE NONCLUSTERED INDEX [IX_SavedItems_TicketServiceId] ON dbo.[SavedItems] ([TicketServiceId]) WHERE [TicketServiceId] IS NOT NULL;
CREATE NONCLUSTERED INDEX [IX_SavedItems_BranchId] ON dbo.[SavedItems] ([BranchId]) WHERE [BranchId] IS NOT NULL;
ALTER TABLE dbo.[SavedItems] WITH CHECK ADD CONSTRAINT [FK_SavedItems_User] FOREIGN KEY ([UserId]) REFERENCES dbo.[AspNetUsers] ([Id]) ON DELETE NO ACTION;
ALTER TABLE dbo.[SavedItems] WITH CHECK ADD CONSTRAINT [FK_SavedItems_OrganizationId] FOREIGN KEY ([OrganizationId]) REFERENCES dbo.[Organizations] ([Id]) ON DELETE NO ACTION;
ALTER TABLE dbo.[SavedItems] WITH CHECK ADD CONSTRAINT [FK_SavedItems_CatalogServiceId] FOREIGN KEY ([CatalogServiceId]) REFERENCES dbo.[CatalogServices] ([Id]) ON DELETE NO ACTION;
ALTER TABLE dbo.[SavedItems] WITH CHECK ADD CONSTRAINT [FK_SavedItems_TicketServiceId] FOREIGN KEY ([TicketServiceId]) REFERENCES dbo.[TicketServices] ([Id]) ON DELETE NO ACTION;
ALTER TABLE dbo.[SavedItems] WITH CHECK ADD CONSTRAINT [FK_SavedItems_BranchId] FOREIGN KEY ([BranchId]) REFERENCES dbo.[Branches] ([Id]) ON DELETE NO ACTION;
CREATE NONCLUSTERED INDEX [IX_PersonalNotifications_Recipient_Source_Created_Id] ON dbo.[PersonalNotifications] ([RecipientUserId],[SourceKind],[CreatedAt],[Id]);
ALTER TABLE dbo.[PersonalNotifications] WITH CHECK ADD CONSTRAINT [FK_PersonalNotifications_User] FOREIGN KEY ([RecipientUserId]) REFERENCES dbo.[AspNetUsers] ([Id]) ON DELETE NO ACTION;
CREATE UNIQUE NONCLUSTERED INDEX [UX_CatalogTerms_Namespace_Code] ON dbo.[CatalogTerms] ([Namespace],[Code]);
CREATE NONCLUSTERED INDEX [IX_CatalogTerms_Namespace_Parent] ON dbo.[CatalogTerms] ([Namespace],[ParentId]);
CREATE NONCLUSTERED INDEX [IX_CatalogTerms_Namespace_Created] ON dbo.[CatalogTerms] ([Namespace],[CreatedAt]);
ALTER TABLE dbo.[CatalogTerms] WITH CHECK ADD CONSTRAINT [FK_CatalogTerms_CategoryParent] FOREIGN KEY ([Namespace],[ParentId]) REFERENCES dbo.[CatalogTerms] ([Namespace],[Id]) ON DELETE NO ACTION;
CREATE UNIQUE NONCLUSTERED INDEX [UX_LocalizedTexts_Kind_Legacy] ON dbo.[LocalizedTexts] ([ResourceKind],[LegacyId]);
CREATE UNIQUE NONCLUSTERED INDEX [UX_LocalizedTexts_Target_Language] ON dbo.[LocalizedTexts] ([ResourceKind],[TargetId],[Language]);
CREATE NONCLUSTERED INDEX [IX_LocalizedTexts_Owner_Kind] ON dbo.[LocalizedTexts] ([OrganizationId],[ResourceKind]);
ALTER TABLE dbo.[LocalizedTexts] WITH CHECK ADD CONSTRAINT [FK_LocalizedTexts_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES dbo.[Organizations] ([Id]) ON DELETE NO ACTION;
ALTER TABLE dbo.[LocalizedTexts] WITH CHECK ADD CONSTRAINT [FK_LocalizedTexts_BranchOwner] FOREIGN KEY ([BranchId],[OrganizationId]) REFERENCES dbo.[Branches] ([Id],[OrganizationId]) ON DELETE NO ACTION;
ALTER TABLE dbo.[LocalizedTexts] WITH CHECK ADD CONSTRAINT [FK_LocalizedTexts_ServiceOwner] FOREIGN KEY ([CatalogServiceId],[OrganizationId]) REFERENCES dbo.[CatalogServices] ([Id],[OrganizationId]) ON DELETE NO ACTION;
ALTER TABLE dbo.[LocalizedTexts] WITH CHECK ADD CONSTRAINT [FK_LocalizedTexts_TicketOwner] FOREIGN KEY ([TicketServiceId],[BranchId],[OrganizationId]) REFERENCES dbo.[TicketServices] ([Id],[BranchId],[OrganizationId]) ON DELETE NO ACTION;
CREATE UNIQUE NONCLUSTERED INDEX [UX_AccommodationNeeds_Booking_Kind] ON dbo.[AccommodationNeeds] ([BookingId],[NeedKind]) WHERE [ScopeKind]='booking';
CREATE UNIQUE NONCLUSTERED INDEX [UX_AccommodationNeeds_Interview_Kind] ON dbo.[AccommodationNeeds] ([InterviewId],[NeedKind]) WHERE [ScopeKind]='interview';
CREATE NONCLUSTERED INDEX [IX_AccommodationNeeds_Scope_Created] ON dbo.[AccommodationNeeds] ([ScopeKind],[CreatedAt]);
ALTER TABLE dbo.[AccommodationNeeds] WITH CHECK ADD CONSTRAINT [FK_AccommodationNeeds_Booking] FOREIGN KEY ([BookingId]) REFERENCES dbo.[Bookings] ([Id]) ON DELETE NO ACTION;
ALTER TABLE dbo.[AccommodationNeeds] WITH CHECK ADD CONSTRAINT [FK_AccommodationNeeds_Interview] FOREIGN KEY ([InterviewId]) REFERENCES dbo.[JobInterviews] ([Id]) ON DELETE NO ACTION;

