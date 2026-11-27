using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Domain.Bookings;
using Wusool.Domain.Billing;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Security;
using Wusool.Domain.Schema.Profiles;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Navigation;
using Wusool.Domain.Schema.Reviews;
using Wusool.Domain.Schema.Bookings;
using Wusool.Domain.Schema.Communication;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Domain.Schema.Billing;
using Wusool.Domain.Schema.Personalization;
using Wusool.Domain.Schema.Administration;

namespace Wusool.Infrastructure.Persistence;

// Explicit mappings for persistent functionality. No lazy loading or seed data.
public static class FullProjectSchema
{
    public static void Configure(ModelBuilder model, bool sqlServer)
    {
        {
            var b = model.Entity<AccountSecurityState>();
            b.ToTable("AccountSecurityStates"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Status).HasMaxLength(500);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.UserId).IsUnique();
        }
        {
            var b = model.Entity<AccountSession>();
            b.ToTable("AccountSessions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.HandleHash).HasMaxLength(32).IsFixedLength();
            b.Property(x => x.DeviceLabel).HasMaxLength(500);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.RevokedAt });
            b.HasIndex(x => x.ExpiresAt);
            b.HasIndex(x => x.HandleHash).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_AccountSessions_Values", "[ExpiresAt] > [IssuedAt]"));
        }
        {
            var b = model.Entity<PermissionDefinition>();
            b.ToTable("PermissionDefinitions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Code).HasMaxLength(100);
            b.HasIndex(x => x.Code).IsUnique();
        }
        {
            var b = model.Entity<RolePermission>();
            b.ToTable("RolePermissions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.RoleId).HasMaxLength(450);
            b.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<PermissionDefinition>().WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
        }
        {
            var b = model.Entity<SecurityEvent>();
            b.ToTable("SecurityEvents"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.ActorId).HasMaxLength(450);
            b.Property(x => x.Event).HasMaxLength(100);
            b.Property(x => x.CorrelationId).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.OccurredAt });
            b.HasIndex(x => new { x.Event, x.OccurredAt });
        }
        {
            var b = model.Entity<PrivilegedAccessRequest>();
            b.ToTable("PrivilegedAccessRequests"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.RequestedById).HasMaxLength(450);
            b.Property(x => x.TargetUserId).HasMaxLength(450);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.ReviewedById).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.TargetUserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.TargetUserId, x.State });
        }
        {
            var b = model.Entity<MediaAsset>();
            b.ToTable("MediaAssets"); b.HasKey(x => x.Id);
            b.HasOne<Organization>().WithMany().HasForeignKey(x=>x.CatalogOrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<CatalogService>().WithMany().HasForeignKey(x=>new{x.CatalogServiceId,x.CatalogOrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
            b.ToTable(t=>t.HasCheckConstraint("CK_MediaAssets_OrganizationServiceScope","[CatalogServiceId] IS NULL OR ([CatalogOrganizationId] IS NOT NULL AND [CatalogBranchId] IS NULL AND [CatalogTicketServiceId] IS NULL AND [CatalogDeclaredPosition] IS NULL)"));
            b.HasOne<Branch>().WithMany().HasForeignKey(x=>new{x.CatalogBranchId,x.CatalogOrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x=>new{x.CatalogTicketServiceId,x.CatalogBranchId}).HasPrincipalKey(x=>new{x.Id,x.BranchId}).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<BranchDeclaredService>().WithMany().HasForeignKey(x=>new{x.CatalogBranchId,x.CatalogDeclaredPosition}).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x=>new{x.CatalogOrganizationId,x.CatalogBranchId,x.CatalogTicketServiceId});
            b.ToTable(t=>t.HasCheckConstraint("CK_MediaAssets_CatalogScope","([CatalogBranchId] IS NULL OR [CatalogOrganizationId] IS NOT NULL) AND ([CatalogTicketServiceId] IS NULL OR [CatalogBranchId] IS NOT NULL) AND ([CatalogDeclaredPosition] IS NULL OR ([CatalogBranchId] IS NOT NULL AND [CatalogTicketServiceId] IS NULL))"));
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.StorageKey).HasMaxLength(500);
            b.Property(x => x.OriginalName).HasMaxLength(500);
            b.Property(x => x.ContentType).HasMaxLength(500);
            b.Property(x => x.ContentHash).HasMaxLength(32).IsFixedLength();
            b.Property(x => x.UploadedById).HasMaxLength(450);
            b.Property(x => x.SourceUrl).HasMaxLength(2048);
            b.Property(x => x.ScanState).HasMaxLength(100);
            b.Property(x => x.AvailabilityState).HasMaxLength(100);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.StorageKey).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_MediaAssets_Values", "[Length] >= 0"));
        }
        {
            var b = model.Entity<OrganizationTranslation>();
            b.ToTable("OrganizationTranslations"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Language).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.OrganizationId, x.Language }).IsUnique();
        }
        {
            var b = model.Entity<BranchTranslation>();
            b.ToTable("BranchTranslations"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Language).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.Language }).IsUnique();
        }
        {
            var b = model.Entity<ServiceCategory>();
            b.ToTable("ServiceCategories"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Code).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.Code).IsUnique();
        }
        {
            var b = model.Entity<ServiceTranslation>();
            b.ToTable("ServiceTranslations"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Language).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasOne<CatalogService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ServiceId, x.Language }).IsUnique();
        }
        {
            var b = model.Entity<TicketServiceTranslation>();
            b.ToTable("TicketServiceTranslations"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Language).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x => x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.TicketServiceId, x.Language }).IsUnique();
        }
        {
            var b = model.Entity<BranchMedia>();
            b.ToTable("BranchMedia"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Kind).HasMaxLength(100);
            b.Property(x => x.Language).HasMaxLength(100);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.MediaAssetId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.Position });
            b.HasIndex(x => new { x.BranchId, x.MediaAssetId }).IsUnique();
        }
        {
            var b = model.Entity<AccessibilityFeature>();
            b.ToTable("AccessibilityFeatures"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Code).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasIndex(x => x.Code).IsUnique();
        }
        {
            var b = model.Entity<BranchFacility>();
            b.ToTable("BranchFacilities"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.VerifiedById).HasMaxLength(450);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<AccessibilityFeature>().WithMany().HasForeignKey(x => x.FeatureId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.EvidenceMediaId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.VerifiedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.FeatureId }).IsUnique();
        }
        {
            var b = model.Entity<BranchAccessibilityAssessment>();
            b.ToTable("BranchAccessibilityAssessments"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Source).HasMaxLength(100);
            b.Property(x => x.Score).HasPrecision(28,10);
            b.Property(x => x.ProviderReference).HasMaxLength(500);
            b.Property(x => x.VerifiedById).HasMaxLength(450);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.VerifiedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.CreatedAt });
        }
        {
            var b = model.Entity<BranchFloor>();
            b.ToTable("BranchFloors"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Key).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.Key }).IsUnique();
        }
        {
            var b = model.Entity<BranchReviewDecision>();
            b.ToTable("BranchReviewDecisions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.ActorId).HasMaxLength(450);
            b.Property(x => x.State).HasMaxLength(100);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.CreatedAt });
        }
        {
            var b = model.Entity<NavigationVersion>();
            b.ToTable("NavigationVersions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.CreatedById).HasMaxLength(450);
            b.Property(x => x.PublishedById).HasMaxLength(450);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.PublishedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.Number }).IsUnique();
        }
        {
            var b = model.Entity<NavigationNode>();
            b.ToTable("NavigationNodes"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Key).HasMaxLength(100);
            b.Property(x => x.Label).HasMaxLength(500);
            b.Property(x => x.X).HasPrecision(28,10);
            b.Property(x => x.Y).HasPrecision(28,10);
            b.Property(x => x.Latitude).HasPrecision(28,10);
            b.Property(x => x.Longitude).HasPrecision(28,10);
            b.Property(x => x.Kind).HasMaxLength(100);
            b.HasOne<NavigationVersion>().WithMany().HasForeignKey(x => x.NavigationVersionId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<BranchFloor>().WithMany().HasForeignKey(x => x.FloorId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.NavigationVersionId, x.Key }).IsUnique();
        }
        {
            var b = model.Entity<NavigationEdge>();
            b.ToTable("NavigationEdges"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Distance).HasPrecision(28,10);
            b.HasOne<NavigationVersion>().WithMany().HasForeignKey(x => x.NavigationVersionId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<NavigationNode>().WithMany().HasForeignKey(x => x.FromNodeId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<NavigationNode>().WithMany().HasForeignKey(x => x.ToNodeId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.NavigationVersionId, x.FromNodeId, x.ToNodeId }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_NavigationEdges_Values", "[FromNodeId] <> [ToNodeId] AND ([Distance] IS NULL OR [Distance] >= 0)"));
        }
        {
            var b = model.Entity<NavigationJourney>();
            b.ToTable("NavigationJourneys"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.State).HasMaxLength(100);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<NavigationVersion>().WithMany().HasForeignKey(x => x.NavigationVersionId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.StartedAt });
        }
        {
            var b = model.Entity<NavigationJourneyStep>();
            b.ToTable("NavigationJourneySteps"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.State).HasMaxLength(100);
            b.HasOne<NavigationJourney>().WithMany().HasForeignKey(x => x.JourneyId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<NavigationNode>().WithMany().HasForeignKey(x => x.NodeId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.JourneyId, x.Position }).IsUnique();
        }
        {
            var b = model.Entity<VisitReview>();
            b.ToTable("VisitReviews"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Title).HasMaxLength(500);
            b.Property(x => x.InformationAccuracy).HasMaxLength(100);
            b.Property(x => x.Recommended).HasMaxLength(100);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.ReviewedById).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.PhotoMediaId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.State, x.CreatedAt });
            b.HasIndex(x => new { x.UserId, x.BookingId }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_VisitReviews_Values", "[Rating] BETWEEN 1 AND 5"));
        }
        {
            // Six append-only histories share one table (migration MergeActivityEvents). Every subject
            // column keeps its own foreign key; the checks pin exactly one subject per Kind.
            var b = model.Entity<Wusool.Domain.Schema.ActivityEvent>();
            b.ToTable("ActivityEvents", t =>
            {
                t.HasCheckConstraint("CK_ActivityEvents_Kind",
                    "([Kind] = 'exam' AND [ExamId] IS NOT NULL AND [Action] IS NOT NULL) OR " +
                    "([Kind] = 'interview' AND [InterviewId] IS NOT NULL AND [Action] IS NOT NULL) OR " +
                    "([Kind] = 'job-offer' AND [OfferId] IS NOT NULL AND [Action] IS NOT NULL) OR " +
                    "([Kind] = 'application' AND [ApplicationId] IS NOT NULL AND [Action] IS NOT NULL) OR " +
                    "([Kind] = 'review-moderation' AND [ReviewId] IS NOT NULL AND [ActorId] IS NOT NULL AND [Action] IS NOT NULL) OR " +
                    "([Kind] = 'support-case' AND [RequestId] IS NOT NULL AND [ToState] IS NOT NULL)");
                t.HasCheckConstraint("CK_ActivityEvents_OneSubject",
                    "(CASE WHEN [ExamId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [InterviewId] IS NULL THEN 0 ELSE 1 END + " +
                    "CASE WHEN [OfferId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ApplicationId] IS NULL THEN 0 ELSE 1 END + " +
                    "CASE WHEN [ReviewId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [RequestId] IS NULL THEN 0 ELSE 1 END) = 1");
            });
            b.HasKey(x => x.Id);
            b.HasDiscriminator<string>("Kind")
                .HasValue<ExamEvent>("exam").HasValue<InterviewEvent>("interview").HasValue<JobOfferEvent>("job-offer")
                .HasValue<RecruitmentApplicationEvent>("application").HasValue<ReviewModerationEvent>("review-moderation")
                .HasValue<SupportCaseEvent>("support-case");
            b.Property<string>("Kind").HasMaxLength(30).IsUnicode(false);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.Property(x => x.ActorId).HasMaxLength(450);
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);
        }
        {
            var b = model.Entity<ExamEvent>();
            b.Property(x => x.Action).HasColumnName("Action").HasMaxLength(100);
            b.Property(x => x.Detail).HasColumnName("Detail");
            b.HasOne<RecruitmentExam>().WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ExamId, x.CreatedAt });
        }
        {
            var b = model.Entity<InterviewEvent>();
            b.Property(x => x.Action).HasColumnName("Action").HasMaxLength(100);
            b.Property(x => x.CandidateMessage).HasColumnName("CandidateMessage");
            b.Property(x => x.PrivateDetail).HasColumnName("PrivateDetail");
            b.HasOne<JobInterview>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.InterviewId, x.CreatedAt });
        }
        {
            var b = model.Entity<JobOfferEvent>();
            b.Property(x => x.Action).HasColumnName("Action").HasMaxLength(100);
            b.HasOne<JobOffer>().WithMany().HasForeignKey(x => x.OfferId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.OfferId, x.CreatedAt });
        }
        {
            var b = model.Entity<RecruitmentApplicationEvent>();
            b.Property(x => x.Action).HasColumnName("Action").HasMaxLength(100);
            b.Property(x => x.CandidateMessage).HasColumnName("CandidateMessage");
            b.Property(x => x.PrivateDetail).HasColumnName("PrivateDetail");
            b.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ApplicationId, x.CreatedAt });
        }
        {
            var b = model.Entity<ReviewModerationEvent>();
            b.Property(x => x.Action).HasColumnName("Action").HasMaxLength(100);
            b.Property(x => x.Reason).HasColumnName("Reason");
            b.HasOne<VisitReview>().WithMany().HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ReviewId, x.CreatedAt });
        }
        {
            var b = model.Entity<SupportCaseEvent>();
            b.Property(x => x.FromState).HasMaxLength(100);
            b.Property(x => x.ToState).HasMaxLength(100);
            b.Property(x => x.Reason).HasColumnName("Reason");
            b.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.RequestId, x.CreatedAt });
        }
        {
            var b = model.Entity<AccessibilityReport>();
            b.ToTable("AccessibilityReports"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Subject).HasMaxLength(500);
            b.Property(x => x.IssueType).HasMaxLength(100);
            b.Property(x => x.Severity).HasMaxLength(100);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.Latitude).HasPrecision(28,10);
            b.Property(x => x.Longitude).HasPrecision(28,10);
            b.Property(x => x.ReviewedById).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.CreatedAt });
            b.HasIndex(x => new { x.BranchId, x.State });
        }
        {
            var b = model.Entity<AccessibilityReportMedia>();
            b.ToTable("AccessibilityReportMedia"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<AccessibilityReport>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.MediaAssetId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ReportId, x.MediaAssetId }).IsUnique();
        }
        {
            var b = model.Entity<PlaceSubmission>();
            b.ToTable("PlaceSubmissions"); b.HasKey(x => x.Id);
            b.Property(x => x.PlaceType).HasMaxLength(100);
            b.Property(x => x.AccessibilityNotes).HasMaxLength(10000);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Name).HasMaxLength(500);
            b.Property(x => x.City).HasMaxLength(500);
            b.Property(x => x.Latitude).HasPrecision(28,10);
            b.Property(x => x.Longitude).HasPrecision(28,10);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.ReviewedById).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.CreatedAt });
            b.HasIndex(x => new { x.State, x.CreatedAt });
        }
        {
            var b = model.Entity<QueueEntry>();
            b.ToTable("QueueEntries"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.State).HasMaxLength(100);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x => x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.State, x.JoinedAt });
            b.HasIndex(x => new { x.UserId, x.JoinedAt });
            b.ToTable(t => t.HasCheckConstraint("CK_QueueEntries_Values", "[Number] > 0"));
        }
        {
            var b = model.Entity<SupportMessage>();
            b.ToTable("SupportMessages"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.ActorId).HasMaxLength(450);
            b.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.RequestId, x.SentAt });
        }
        {
            var b = model.Entity<SupportAttachment>();
            b.ToTable("SupportAttachments"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<SupportMessage>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.MediaAssetId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.RequestId);
        }
        {
            var b = model.Entity<Announcement>();
            b.ToTable("Announcements"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Title).HasMaxLength(500);
            b.Property(x => x.Audience).HasMaxLength(100);
            b.Property(x => x.CreatedById).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.Enabled, x.StartsAt, x.EndsAt });
        }
        {
            var b = model.Entity<AnnouncementRead>();
            b.ToTable("AnnouncementReads"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<Announcement>().WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.AnnouncementId, x.UserId }).IsUnique();
        }
        {
            var b = model.Entity<DeliveryOutbox>();
            b.ToTable("DeliveryOutbox"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.RecipientUserId).HasMaxLength(450);
            b.Property(x => x.Channel).HasMaxLength(100);
            b.Property(x => x.Destination).HasMaxLength(500);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.ProviderReference).HasMaxLength(500);
            b.Property(x => x.LastErrorCode).HasMaxLength(100);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.State, x.NextAttemptAt });
            b.ToTable(t => t.HasCheckConstraint("CK_DeliveryOutbox_Values", "[Attempts] >= 0"));
        }
        {
            var b = model.Entity<AdminNotification>();
            b.ToTable("AdminNotifications"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.RecipientId).HasMaxLength(450);
            b.Property(x => x.Title).HasMaxLength(500);
            b.Property(x => x.ResourceType).HasMaxLength(100);
            b.Property(x => x.ResourceReference).HasMaxLength(500);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.RecipientId, x.CreatedAt });
        }
        {
            var b = model.Entity<JobVacancy>();
            b.ToTable("JobVacancies"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Title).HasMaxLength(500);
            b.Property(x => x.EmploymentType).HasMaxLength(100);
            b.Property(x => x.WorkArrangement).HasMaxLength(100);
            b.Property(x => x.BranchNameSnapshot).HasMaxLength(500);
            b.Property(x => x.BranchCitySnapshot).HasMaxLength(500);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.ReviewedById).HasMaxLength(450);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.OrganizationId, x.State });
            b.HasIndex(x => new { x.State, x.ClosingDate });
            b.ToTable(t => t.HasCheckConstraint("CK_JobVacancies_Values", "[Positions] BETWEEN 1 AND 10000"));
        }
        {
            var b = model.Entity<JobApplication>();
            b.ToTable("JobApplications"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.TitleSnapshot).HasMaxLength(500);
            b.Property(x => x.ProfileFingerprint).HasMaxLength(32).IsFixedLength();
            b.Property(x => x.Decision).HasMaxLength(100);
            b.Property(x => x.EmploymentStatus).HasMaxLength(100);
            b.HasOne<JobVacancy>().WithMany().HasForeignKey(x => x.VacancyId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.CreatedAt });
            b.HasIndex(x => new { x.VacancyId, x.Decision });
            b.HasIndex(x => new { x.UserId, x.VacancyId }).IsUnique();
        }
        {
            var b = model.Entity<ApplicationProfileSnapshot>();
            b.ToTable("ApplicationProfileSnapshots"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.DisplayName).HasMaxLength(500);
            b.Property(x => x.FirstName).HasMaxLength(500);
            b.Property(x => x.LastName).HasMaxLength(500);
            b.Property(x => x.Email).HasMaxLength(500);
            b.Property(x => x.Phone).HasMaxLength(500);
            b.Property(x => x.City).HasMaxLength(500);
            b.Property(x => x.EducationLevel).HasMaxLength(500);
            b.Property(x => x.University).HasMaxLength(500);
            b.Property(x => x.Major).HasMaxLength(500);
            b.Property(x => x.GraduationYear).HasMaxLength(500);
            b.Property(x => x.Gpa).HasMaxLength(500);
            b.Property(x => x.EmploymentStatus).HasMaxLength(500);
            b.Property(x => x.YearsExperience).HasMaxLength(500);
            b.Property(x => x.LinkedInUrl).HasMaxLength(2048);
            b.Property(x => x.PortfolioUrl).HasMaxLength(2048);
            b.Property(x => x.CvVersionReference).HasMaxLength(500);
            b.Property(x => x.CvOriginalName).HasMaxLength(500);
            b.Property(x => x.CvContentHash).HasMaxLength(32).IsFixedLength();
            b.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.CvMediaId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.ApplicationId).IsUnique();
        }
        {
            var b = model.Entity<RecruitmentExam>();
            b.ToTable("RecruitmentExams"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Title).HasMaxLength(500);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.Score).HasPrecision(28,10);
            b.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ApplicationId, x.CreatedAt });
            b.HasIndex(x => new { x.State, x.DeadlineAt });
            b.ToTable(t => t.HasCheckConstraint("CK_RecruitmentExams_Values", "[DeadlineAt] > [StartsAt] AND [DurationMinutes] BETWEEN 5 AND 240 AND [MaxScore] BETWEEN 10 AND 1000 AND [PassScore] BETWEEN 1 AND [MaxScore]"));
        }
        {
            var b = model.Entity<ExamQuestion>();
            b.ToTable("ExamQuestions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Kind).HasMaxLength(100);
            b.Property(x => x.Points).HasPrecision(28,10);
            b.HasOne<RecruitmentExam>().WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ExamId, x.Position }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_ExamQuestions_Values", "[Points] > 0"));
        }
        {
            var b = model.Entity<ExamOption>();
            b.ToTable("ExamOptions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<ExamQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.QuestionId, x.Position }).IsUnique();
        }
        {
            var b = model.Entity<ExamAnswer>();
            b.ToTable("ExamAnswers"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<ExamQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<ExamOption>().WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.QuestionId).IsUnique();
        }
        {
            var b = model.Entity<JobInterview>();
            b.ToTable("JobInterviews"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.InterviewerId).HasMaxLength(450);
            b.Property(x => x.InterviewerNameSnapshot).HasMaxLength(500);
            b.Property(x => x.BranchNameSnapshot).HasMaxLength(500);
            b.Property(x => x.BranchCitySnapshot).HasMaxLength(500);
            if (sqlServer) b.ToTable(t => t.HasCheckConstraint("CK_JobInterviews_AccessibilitySnapshotJson", "[AccessibilitySnapshotJson] IS NULL OR ISJSON([AccessibilitySnapshotJson]) = 1"));
            b.Property(x => x.Mode).HasMaxLength(100);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.Confirmation).HasMaxLength(100);
            b.Property(x => x.Outcome).HasMaxLength(100);
            b.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.InterviewerId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.InterviewerId, x.StartsAt, x.EndsAt });
            b.HasIndex(x => new { x.ApplicationId, x.Round }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_JobInterviews_Values", "[EndsAt] > [StartsAt] AND [Round] > 0"));
        }
        {
            var b = model.Entity<InterviewSupport>();
            b.ToTable("InterviewSupport"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Kind).HasMaxLength(100);
            b.HasOne<JobInterview>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.InterviewId, x.Kind }).IsUnique();
        }
        {
            var b = model.Entity<JobOffer>();
            b.ToTable("JobOffers"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.EmploymentStatus).HasMaxLength(100);
            b.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ApplicationId, x.CreatedAt });
        }
        {
            var b = model.Entity<SubscriptionPlan>();
            b.ToTable("SubscriptionPlans"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Code).HasMaxLength(100);
            b.Property(x => x.Name).HasMaxLength(500);
            b.HasIndex(x => x.Code).IsUnique();
        }
        {
            var b = model.Entity<PlanPrice>();
            b.ToTable("PlanPrices"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.BillingCycle).HasMaxLength(100);
            b.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
            b.Property(x => x.Amount).HasPrecision(19,4);
            b.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.PlanId, x.BillingCycle, x.Currency });
            b.ToTable(t => t.HasCheckConstraint("CK_PlanPrices_Values", "[Amount] >= 0 AND ([ValidTo] IS NULL OR [ValidFrom] IS NULL OR [ValidTo] > [ValidFrom])"));
        }
        {
            var b = model.Entity<PlanEntitlement>();
            b.ToTable("PlanEntitlements"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Code).HasMaxLength(100);
            b.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.PlanId, x.Code }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_PlanEntitlements_Values", "[Limit] IS NULL OR [Limit] >= 0"));
        }
        {
            var b = model.Entity<Invoice>();
            b.ToTable("Invoices"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Number).HasMaxLength(100);
            b.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
            b.Property(x => x.Total).HasPrecision(19,4);
            b.Property(x => x.State).HasMaxLength(100);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Subscription>().WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
            b.HasIndex(x => x.Number).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_Invoices_Values", "[Total] >= 0"));
        }
        {
            var b = model.Entity<InvoiceLine>();
            b.ToTable("InvoiceLines"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Quantity).HasPrecision(28,10);
            b.Property(x => x.UnitAmount).HasPrecision(19,4);
            b.Property(x => x.Total).HasPrecision(19,4);
            b.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.InvoiceId, x.Position }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_InvoiceLines_Values", "[Quantity] > 0 AND [UnitAmount] >= 0 AND [Total] >= 0"));
        }
        {
            var b = model.Entity<PaymentTransaction>();
            b.ToTable("PaymentTransactions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Provider).HasMaxLength(100);
            b.Property(x => x.IdempotencyKey).HasMaxLength(100);
            b.Property(x => x.ProviderReference).HasMaxLength(500);
            b.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
            b.Property(x => x.Amount).HasPrecision(19,4);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.FailureCode).HasMaxLength(100);
            b.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.InvoiceId, x.CreatedAt });
            b.HasIndex(x => new { x.Provider, x.IdempotencyKey }).IsUnique();
            b.HasIndex(x => new { x.Provider, x.ProviderReference }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_PaymentTransactions_Values", "[Amount] >= 0"));
        }
        {
            var b = model.Entity<PaymentProviderEvent>();
            b.ToTable("PaymentProviderEvents"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Provider).HasMaxLength(100);
            b.Property(x => x.ExternalId).HasMaxLength(100);
            b.Property(x => x.PayloadHash).HasMaxLength(32).IsFixedLength();
            b.HasOne<PaymentTransaction>().WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.Provider, x.ExternalId }).IsUnique();
        }
        {
            var b = model.Entity<OrganizationFavorite>();
            b.ToTable("OrganizationFavorites"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.OrganizationId }).IsUnique();
        }
        {
            var b = model.Entity<ServiceFavorite>();
            b.ToTable("ServiceFavorites"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<CatalogService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.ServiceId }).IsUnique();
        }
        {
            var b = model.Entity<TicketServiceFavorite>();
            b.ToTable("TicketServiceFavorites"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x => x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.UserId, x.TicketServiceId }).IsUnique();
        }
        {
            var b = model.Entity<PlatformSetting>();
            b.ToTable("PlatformSettings"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Key).HasMaxLength(100);
            b.Property(x => x.ValueType).HasMaxLength(100);
            b.Property(x => x.UpdatedById).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UpdatedById).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.Key).IsUnique();
        }
        {
            var b = model.Entity<ConfigurationVersion>();
            b.ToTable("ConfigurationVersions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.ResourceType).HasMaxLength(100);
            b.Property(x => x.ResourceKey).HasMaxLength(500);
            if (sqlServer) b.ToTable(t => t.HasCheckConstraint("CK_ConfigurationVersions_DefinitionJson", "ISJSON([DefinitionJson]) = 1"));
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.AuthorId).HasMaxLength(450);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ResourceType, x.ResourceKey, x.Number }).IsUnique();
        }
        {
            var b = model.Entity<RuntimeIncident>();
            b.ToTable("RuntimeIncidents"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.CorrelationId).HasMaxLength(100);
            b.Property(x => x.Code).HasMaxLength(100);
            b.Property(x => x.Route).HasMaxLength(500);
            b.HasIndex(x => x.OccurredAt);
            b.HasIndex(x => new { x.Code, x.OccurredAt });
        }
        {
            var b = model.Entity<MaintenanceWindow>();
            b.ToTable("MaintenanceWindows"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Scope).HasMaxLength(100);
            b.HasIndex(x => new { x.Enabled, x.StartsAt });
            b.ToTable(t => t.HasCheckConstraint("CK_MaintenanceWindows_Values", "[EndsAt] IS NULL OR [EndsAt] > [StartsAt]"));
        }
        {
            var b = model.Entity<AiAnalysisJob>();
            b.ToTable("AiAnalysisJobs"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.ProviderReference).HasMaxLength(500);
            if (sqlServer) b.ToTable(t => t.HasCheckConstraint("CK_AiAnalysisJobs_ResultJson", "[ResultJson] IS NULL OR ISJSON([ResultJson]) = 1"));
            b.Property(x => x.ErrorCode).HasMaxLength(100);
            b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BranchId, x.CreatedAt });
            b.HasIndex(x => new { x.UserId, x.CreatedAt });
        }
        {
            var b = model.Entity<TicketServiceWeeklyHour>();
            b.ToTable("TicketServiceWeeklyHours"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x => x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.TicketServiceId, x.Day, x.Position }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_TicketServiceWeeklyHours_Values", "[Day] BETWEEN 0 AND 6 AND ([IsOpen] = 0 OR ([OpenMinute] IS NOT NULL AND [CloseMinute] IS NOT NULL AND [OpenMinute] >= 0 AND [CloseMinute] <= 1440 AND [CloseMinute] > [OpenMinute]))"));
        }
        {
            var b = model.Entity<TicketServiceClosedDate>();
            b.ToTable("TicketServiceClosedDates"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x => x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.TicketServiceId, x.Date }).IsUnique();
        }
        {
            var b = model.Entity<TicketServiceSpecialHour>();
            b.ToTable("TicketServiceSpecialHours"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<TicketService>().WithMany().HasForeignKey(x => x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.TicketServiceId, x.Date, x.Position }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_TicketServiceSpecialHours_Values", "[IsClosed] = 1 OR ([OpenMinute] IS NOT NULL AND [CloseMinute] IS NOT NULL AND [OpenMinute] >= 0 AND [CloseMinute] <= 1440 AND [CloseMinute] > [OpenMinute])"));
        }
        {
            var b = model.Entity<ReviewAccessibilityFeature>();
            b.ToTable("ReviewAccessibilityFeatures"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.FeatureKey).HasMaxLength(100);
            b.HasOne<VisitReview>().WithMany().HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ReviewId, x.FeatureKey }).IsUnique();
        }
        {
            var b = model.Entity<VacancyQuestion>();
            b.ToTable("VacancyQuestions"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Label).HasMaxLength(500);
            b.HasOne<JobVacancy>().WithMany().HasForeignKey(x => x.VacancyId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.VacancyId, x.Position }).IsUnique();
        }
        {
            var b = model.Entity<ApplicationAnswer>();
            b.ToTable("ApplicationAnswers"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<JobVacancy>().WithMany().HasForeignKey(x => x.VacancyId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<VacancyQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.ApplicationId, x.QuestionId }).IsUnique();
        }
        {
            var b = model.Entity<BookingSupportNeed>();
            b.ToTable("BookingSupportNeeds"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Kind).HasMaxLength(100);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.BookingId, x.Kind }).IsUnique();
        }
        {
            var b = model.Entity<OrganizationLegalProfile>();
            b.ToTable("OrganizationLegalProfiles"); b.HasKey(x => x.Id);
            b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.RegistrationNumber).HasMaxLength(500);
            b.Property(x => x.RepresentativeName).HasMaxLength(500);
            b.Property(x => x.RepresentativeJobTitle).HasMaxLength(500);
            b.Property(x => x.ContactEmail).HasMaxLength(500);
            b.Property(x => x.ContactPhone).HasMaxLength(500);
            b.Property(x => x.CountryCode).HasMaxLength(100);
            b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => x.OrganizationId).IsUnique();
        }
        model.Entity<NavigationNode>().HasAlternateKey(x => new { x.Id, x.NavigationVersionId });
        model.Entity<NavigationEdge>().HasOne<NavigationNode>().WithMany().HasForeignKey(x => new { x.FromNodeId, x.NavigationVersionId }).HasPrincipalKey(x => new { x.Id, x.NavigationVersionId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<NavigationEdge>().HasOne<NavigationNode>().WithMany().HasForeignKey(x => new { x.ToNodeId, x.NavigationVersionId }).HasPrincipalKey(x => new { x.Id, x.NavigationVersionId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<ExamOption>().HasAlternateKey(x => new { x.Id, x.QuestionId });
        model.Entity<ExamAnswer>().HasOne<ExamOption>().WithMany().HasForeignKey(x => new { x.OptionId, x.QuestionId }).HasPrincipalKey(x => new { x.Id, x.QuestionId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<SupportMessage>().HasAlternateKey(x => new { x.Id, x.RequestId });
        model.Entity<SupportAttachment>().HasOne<SupportMessage>().WithMany().HasForeignKey(x => new { x.MessageId, x.RequestId }).HasPrincipalKey(x => new { x.Id, x.RequestId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<QueueEntry>().HasOne<TicketService>().WithMany().HasForeignKey(x => new { x.TicketServiceId, x.BranchId }).HasPrincipalKey(x => new { x.Id, x.BranchId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<VisitReview>().HasOne<Booking>().WithMany().HasForeignKey(x => new { x.BookingId, x.UserId, x.BranchId }).HasPrincipalKey(x => new { x.Id, x.UserId, x.BranchId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<JobVacancy>().HasOne<Branch>().WithMany().HasForeignKey(x => new { x.BranchId, x.OrganizationId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<JobVacancy>().HasAlternateKey(x => new { x.Id, x.OrganizationId });
        model.Entity<JobApplication>().HasAlternateKey(x => new { x.Id, x.OrganizationId, x.UserId });
        model.Entity<JobApplication>().HasAlternateKey(x => new { x.Id, x.VacancyId });
        model.Entity<JobApplication>().HasOne<JobVacancy>().WithMany().HasForeignKey(x => new { x.VacancyId, x.OrganizationId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<JobInterview>().HasOne<JobApplication>().WithMany().HasForeignKey(x => new { x.ApplicationId, x.OrganizationId, x.UserId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId, x.UserId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<JobInterview>().HasOne<Branch>().WithMany().HasForeignKey(x => new { x.BranchId, x.OrganizationId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<JobInterview>().HasOne<Booking>().WithMany().HasForeignKey(x => new { x.BookingId, x.UserId, x.BranchId }).HasPrincipalKey(x => new { x.Id, x.UserId, x.BranchId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<JobInterview>().ToTable(t => t.HasCheckConstraint("CK_JobInterviews_VisitBranch", "[BookingId] IS NULL OR [BranchId] IS NOT NULL"));
        model.Entity<VacancyQuestion>().HasAlternateKey(x => new { x.Id, x.VacancyId });
        model.Entity<ApplicationAnswer>().HasOne<VacancyQuestion>().WithMany().HasForeignKey(x => new { x.QuestionId, x.VacancyId }).HasPrincipalKey(x => new { x.Id, x.VacancyId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<ApplicationAnswer>().HasOne<JobApplication>().WithMany().HasForeignKey(x => new { x.ApplicationId, x.VacancyId }).HasPrincipalKey(x => new { x.Id, x.VacancyId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<QueueEntry>().HasOne<Booking>().WithMany().HasForeignKey(x => new { x.BookingId, x.UserId, x.BranchId }).HasPrincipalKey(x => new { x.Id, x.UserId, x.BranchId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<CatalogService>().HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<TicketService>().HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Subscription>().HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Subscription>().HasAlternateKey(x => new { x.Id, x.OrganizationId });
        model.Entity<Invoice>().HasOne<Subscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.OrganizationId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<SupportRequest>().HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<SupportRequest>().HasOne<Branch>().WithMany().HasForeignKey(x => new { x.BranchId, x.OrganizationId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.NoAction);
        model.Entity<SupportRequest>().ToTable(t => t.HasCheckConstraint("CK_SupportRequests_BranchScope", "[BranchId] IS NULL OR [OrganizationId] IS NOT NULL"));
    }
}
