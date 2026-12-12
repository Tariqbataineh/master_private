using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Database consolidation (2026-11-22), 9 tables into 2, no feature removed:
    ///  * ActivityEvents  = ExamEvents + InterviewEvents + JobOfferEvents + RecruitmentApplicationEvents
    ///                      + ReviewModerationEvents + SupportCaseEvents (EF TPH, discriminator Kind).
    ///    Every subject keeps its own column and foreign key; CK_ActivityEvents_* pin one subject per kind.
    ///  * UserPreferences = UserDisplayPreferences + UserAccessibilityPreferences + UserAccessNeeds
    ///    (one row per user, one independent version per section; UserAccessNeedSelections now
    ///    references UserPreferences).
    /// Every row is copied with its original Id/Version/timestamps and the copy is count-checked
    /// inside the same transaction before the old tables are dropped. Down cannot rebuild the old
    /// tables: restore C:\Users\Public\Wusool_Dev-20261122-before-merge.bak instead.
    /// </summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261122120000_MergeActivityEventsAndUserPreferences")]
    public partial class MergeActivityEventsAndUserPreferences : Migration
    {
        internal const string UpSql = """
            CREATE TABLE [ActivityEvents] (
                [Id] uniqueidentifier NOT NULL,
                [ActorId] nvarchar(450) NULL,
                [Version] uniqueidentifier NOT NULL,
                [CreatedAt] datetimeoffset NOT NULL,
                [UpdatedAt] datetimeoffset NOT NULL,
                [Kind] varchar(30) NOT NULL,
                [RequestId] uniqueidentifier NULL,
                [FromState] nvarchar(100) NULL,
                [ToState] nvarchar(100) NULL,
                [Reason] nvarchar(max) NULL,
                [ExamId] uniqueidentifier NULL,
                [Action] nvarchar(100) NULL,
                [Detail] nvarchar(max) NULL,
                [InterviewId] uniqueidentifier NULL,
                [CandidateMessage] nvarchar(max) NULL,
                [PrivateDetail] nvarchar(max) NULL,
                [OfferId] uniqueidentifier NULL,
                [ApplicationId] uniqueidentifier NULL,
                [ReviewId] uniqueidentifier NULL,
                CONSTRAINT [PK_ActivityEvents] PRIMARY KEY ([Id]),
                CONSTRAINT [CK_ActivityEvents_Kind] CHECK (([Kind] = 'exam' AND [ExamId] IS NOT NULL AND [Action] IS NOT NULL) OR ([Kind] = 'interview' AND [InterviewId] IS NOT NULL AND [Action] IS NOT NULL) OR ([Kind] = 'job-offer' AND [OfferId] IS NOT NULL AND [Action] IS NOT NULL) OR ([Kind] = 'application' AND [ApplicationId] IS NOT NULL AND [Action] IS NOT NULL) OR ([Kind] = 'review-moderation' AND [ReviewId] IS NOT NULL AND [ActorId] IS NOT NULL AND [Action] IS NOT NULL) OR ([Kind] = 'support-case' AND [RequestId] IS NOT NULL AND [ToState] IS NOT NULL)),
                CONSTRAINT [CK_ActivityEvents_OneSubject] CHECK ((CASE WHEN [ExamId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [InterviewId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [OfferId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ApplicationId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ReviewId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [RequestId] IS NULL THEN 0 ELSE 1 END) = 1),
                CONSTRAINT [FK_ActivityEvents_AspNetUsers_ActorId] FOREIGN KEY ([ActorId]) REFERENCES [AspNetUsers] ([Id]),
                CONSTRAINT [FK_ActivityEvents_JobApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [JobApplications] ([Id]),
                CONSTRAINT [FK_ActivityEvents_JobInterviews_InterviewId] FOREIGN KEY ([InterviewId]) REFERENCES [JobInterviews] ([Id]),
                CONSTRAINT [FK_ActivityEvents_JobOffers_OfferId] FOREIGN KEY ([OfferId]) REFERENCES [JobOffers] ([Id]),
                CONSTRAINT [FK_ActivityEvents_RecruitmentExams_ExamId] FOREIGN KEY ([ExamId]) REFERENCES [RecruitmentExams] ([Id]),
                CONSTRAINT [FK_ActivityEvents_SupportRequests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [SupportRequests] ([Id]),
                CONSTRAINT [FK_ActivityEvents_VisitReviews_ReviewId] FOREIGN KEY ([ReviewId]) REFERENCES [VisitReviews] ([Id])
            );
            CREATE INDEX [IX_ActivityEvents_ActorId] ON [ActivityEvents] ([ActorId]);
            CREATE INDEX [IX_ActivityEvents_CreatedAt] ON [ActivityEvents] ([CreatedAt]);
            CREATE INDEX [IX_ActivityEvents_ApplicationId_CreatedAt] ON [ActivityEvents] ([ApplicationId], [CreatedAt]);
            CREATE INDEX [IX_ActivityEvents_ExamId_CreatedAt] ON [ActivityEvents] ([ExamId], [CreatedAt]);
            CREATE INDEX [IX_ActivityEvents_InterviewId_CreatedAt] ON [ActivityEvents] ([InterviewId], [CreatedAt]);
            CREATE INDEX [IX_ActivityEvents_OfferId_CreatedAt] ON [ActivityEvents] ([OfferId], [CreatedAt]);
            CREATE INDEX [IX_ActivityEvents_RequestId_CreatedAt] ON [ActivityEvents] ([RequestId], [CreatedAt]);
            CREATE INDEX [IX_ActivityEvents_ReviewId_CreatedAt] ON [ActivityEvents] ([ReviewId], [CreatedAt]);

            INSERT [ActivityEvents] ([Id],[Kind],[ActorId],[Action],[Detail],[ExamId],[Version],[CreatedAt],[UpdatedAt])
            SELECT [Id],'exam',[ActorId],[Action],[Detail],[ExamId],[Version],[CreatedAt],[UpdatedAt] FROM [ExamEvents];
            INSERT [ActivityEvents] ([Id],[Kind],[ActorId],[Action],[CandidateMessage],[PrivateDetail],[InterviewId],[Version],[CreatedAt],[UpdatedAt])
            SELECT [Id],'interview',[ActorId],[Action],[CandidateMessage],[PrivateDetail],[InterviewId],[Version],[CreatedAt],[UpdatedAt] FROM [InterviewEvents];
            INSERT [ActivityEvents] ([Id],[Kind],[ActorId],[Action],[OfferId],[Version],[CreatedAt],[UpdatedAt])
            SELECT [Id],'job-offer',[ActorId],[Action],[OfferId],[Version],[CreatedAt],[UpdatedAt] FROM [JobOfferEvents];
            INSERT [ActivityEvents] ([Id],[Kind],[ActorId],[Action],[CandidateMessage],[PrivateDetail],[ApplicationId],[Version],[CreatedAt],[UpdatedAt])
            SELECT [Id],'application',[ActorId],[Action],[CandidateMessage],[PrivateDetail],[ApplicationId],[Version],[CreatedAt],[UpdatedAt] FROM [RecruitmentApplicationEvents];
            INSERT [ActivityEvents] ([Id],[Kind],[ActorId],[Action],[Reason],[ReviewId],[Version],[CreatedAt],[UpdatedAt])
            SELECT [Id],'review-moderation',[ActorId],[Action],[Reason],[ReviewId],[Version],[CreatedAt],[UpdatedAt] FROM [ReviewModerationEvents];
            INSERT [ActivityEvents] ([Id],[Kind],[ActorId],[FromState],[ToState],[Reason],[RequestId],[Version],[CreatedAt],[UpdatedAt])
            SELECT [Id],'support-case',[ActorId],[FromState],[ToState],[Reason],[RequestId],[Version],[CreatedAt],[UpdatedAt] FROM [SupportCaseEvents];

            IF (SELECT COUNT_BIG(*) FROM [ActivityEvents]) <>
               (SELECT COUNT_BIG(*) FROM [ExamEvents]) + (SELECT COUNT_BIG(*) FROM [InterviewEvents]) + (SELECT COUNT_BIG(*) FROM [JobOfferEvents])
             + (SELECT COUNT_BIG(*) FROM [RecruitmentApplicationEvents]) + (SELECT COUNT_BIG(*) FROM [ReviewModerationEvents]) + (SELECT COUNT_BIG(*) FROM [SupportCaseEvents])
                THROW 51001, 'ActivityEvents copy count mismatch; nothing was changed.', 1;

            CREATE TABLE [UserPreferences] (
                [UserId] nvarchar(450) NOT NULL,
                [Language] nvarchar(100) NULL,
                [Theme] nvarchar(100) NULL,
                [DisplayVersion] uniqueidentifier NULL,
                [Size] nvarchar(10) NULL,
                [Contrast] bit NOT NULL,
                [Motion] bit NOT NULL,
                [Focus] bit NOT NULL,
                [Magnify] bit NOT NULL,
                [AccessibilityVersion] uniqueidentifier NULL,
                [GuidanceMethod] nvarchar(10) NULL,
                [NeedsVersion] uniqueidentifier NULL,
                [CreatedAt] datetimeoffset NOT NULL,
                [UpdatedAt] datetimeoffset NOT NULL,
                CONSTRAINT [PK_UserPreferences] PRIMARY KEY ([UserId]),
                CONSTRAINT [CK_UserPreferences_Display] CHECK ([DisplayVersion] IS NOT NULL OR ([Language] IS NULL AND [Theme] IS NULL)),
                CONSTRAINT [CK_UserPreferences_Guidance] CHECK (([NeedsVersion] IS NULL AND [GuidanceMethod] IS NULL) OR ([NeedsVersion] IS NOT NULL AND [GuidanceMethod] IN ('text','voice','both'))),
                CONSTRAINT [CK_UserPreferences_Size] CHECK (([AccessibilityVersion] IS NULL AND [Size] IS NULL) OR ([AccessibilityVersion] IS NOT NULL AND [Size] IN ('normal','large','xlarge'))),
                CONSTRAINT [FK_UserPreferences_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id])
            );

            INSERT [UserPreferences] ([UserId],[Language],[Theme],[DisplayVersion],[Size],[Contrast],[Motion],[Focus],[Magnify],[AccessibilityVersion],[GuidanceMethod],[NeedsVersion],[CreatedAt],[UpdatedAt])
            SELECT u.[UserId], d.[Language], d.[Theme], d.[Version],
                   a.[Size], ISNULL(a.[Contrast],0), ISNULL(a.[Motion],0), ISNULL(a.[Focus],0), ISNULL(a.[Magnify],0), a.[Version],
                   n.[GuidanceMethod], n.[Version],
                   COALESCE(CASE WHEN d.[CreatedAt] <= ISNULL(n.[CreatedAt], d.[CreatedAt]) THEN d.[CreatedAt] END, n.[CreatedAt], d.[CreatedAt], SYSDATETIMEOFFSET()),
                   COALESCE(CASE WHEN d.[UpdatedAt] >= ISNULL(n.[UpdatedAt], d.[UpdatedAt]) THEN d.[UpdatedAt] END, n.[UpdatedAt], d.[UpdatedAt], SYSDATETIMEOFFSET())
            FROM (SELECT [UserId] FROM [UserDisplayPreferences] UNION SELECT [UserId] FROM [UserAccessibilityPreferences] UNION SELECT [UserId] FROM [UserAccessNeeds]) u
            LEFT JOIN [UserDisplayPreferences] d ON d.[UserId] = u.[UserId]
            LEFT JOIN [UserAccessibilityPreferences] a ON a.[UserId] = u.[UserId]
            LEFT JOIN [UserAccessNeeds] n ON n.[UserId] = u.[UserId];

            IF (SELECT COUNT_BIG(*) FROM [UserPreferences] WHERE [DisplayVersion] IS NOT NULL) <> (SELECT COUNT_BIG(*) FROM [UserDisplayPreferences])
            OR (SELECT COUNT_BIG(*) FROM [UserPreferences] WHERE [AccessibilityVersion] IS NOT NULL) <> (SELECT COUNT_BIG(*) FROM [UserAccessibilityPreferences])
            OR (SELECT COUNT_BIG(*) FROM [UserPreferences] WHERE [NeedsVersion] IS NOT NULL) <> (SELECT COUNT_BIG(*) FROM [UserAccessNeeds])
                THROW 51002, 'UserPreferences copy count mismatch; nothing was changed.', 1;

            ALTER TABLE [UserAccessNeedSelections] DROP CONSTRAINT [FK_UserAccessNeedSelections_UserAccessNeeds_UserId];
            ALTER TABLE [UserAccessNeedSelections] ADD CONSTRAINT [FK_UserAccessNeedSelections_UserPreferences_UserId] FOREIGN KEY ([UserId]) REFERENCES [UserPreferences] ([UserId]);

            DROP TABLE [ExamEvents];
            DROP TABLE [InterviewEvents];
            DROP TABLE [JobOfferEvents];
            DROP TABLE [RecruitmentApplicationEvents];
            DROP TABLE [ReviewModerationEvents];
            DROP TABLE [SupportCaseEvents];
            DROP TABLE [UserDisplayPreferences];
            DROP TABLE [UserAccessibilityPreferences];
            DROP TABLE [UserAccessNeeds];
            """;

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(UpSql);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("Merged tables cannot be split back by a migration; restore the pre-migration backup.");
    }
}
