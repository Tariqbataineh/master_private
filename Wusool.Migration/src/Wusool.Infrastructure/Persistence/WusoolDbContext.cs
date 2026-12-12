using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Wusool.Infrastructure.Persistence;

// String-key Identity with separate, explicitly mapped business aggregates.
public sealed partial class WusoolDbContext : IdentityDbContext<IdentityUser, IdentityRole, string>
{
    public bool Uses136Compatibility { get; }
    public bool Uses136ExpandedModel { get; }
    public bool Uses136FinalModel { get; }
    private readonly Wusool.Infrastructure.Profiles.NotificationEmailStaging? emailStaging;
    public WusoolDbContext(DbContextOptions<WusoolDbContext> options, Consolidation136Settings? architecture = null,Wusool.Infrastructure.Profiles.NotificationEmailStaging? emailStaging=null) : base(options)
    {
        this.emailStaging=emailStaging;
        Uses136Compatibility = architecture?.Enabled == true;
        Uses136ExpandedModel = architecture?.ExpandedModelOnly == true;
        Uses136FinalModel = architecture?.FinalModelOnly == true;
        if (Uses136Compatibility && Uses136ExpandedModel) throw new InvalidOperationException("Migration preview and application modes cannot be combined.");
        ChangeTracker.LazyLoadingEnabled = false;
    }
    public DbSet<Wusool.Domain.Profiles.UserProfile> UserProfiles => Set<Wusool.Domain.Profiles.UserProfile>();
    public DbSet<Wusool.Domain.Profiles.UserCareerProfile> UserCareerProfiles => Set<Wusool.Domain.Profiles.UserCareerProfile>();
    public DbSet<Wusool.Domain.Profiles.UserCvDocument> UserCvDocuments => Set<Wusool.Domain.Profiles.UserCvDocument>();
    public DbSet<Wusool.Domain.Profiles.PrivateStoredFile> PrivateStoredFiles
    => Set<Wusool.Domain.Profiles.PrivateStoredFile>();
    // Components stored as column groups inside their parent's row carry a stored "present" flag that EF cannot infer.
    // It flips with the dependent: Added -> true, Deleted -> false (compat runtime model only).
    private void SyncPresenceFlags()
    {
        if (!Uses136Compatibility) return;
        SyncCareerFlag();
        SyncEntitlementFlag();
        foreach (var proposal in ChangeTracker.Entries<Wusool.Domain.Bookings.BookingProposal>().ToList())
        {
            if (proposal.State is not (EntityState.Added or EntityState.Deleted)) continue;
            var owner = ChangeTracker.Entries<Wusool.Domain.Bookings.Booking>()
                .FirstOrDefault(b => b.Entity.Id == proposal.Entity.BookingId);
            if (owner is { State: not (EntityState.Deleted or EntityState.Detached) })
                owner.Property("ProposalPresent").CurrentValue = proposal.State == EntityState.Added;
        }
    }

    private void SyncEntitlementFlag()
    {
        foreach (var e in ChangeTracker.Entries<Wusool.Domain.Billing.SubscriptionEntitlements>().ToList())
        {
            if (e.State is not (EntityState.Added or EntityState.Deleted)) continue;
            var owner = ChangeTracker.Entries<Wusool.Domain.Billing.Subscription>()
                .FirstOrDefault(b => b.Entity.Id == e.Entity.SubscriptionId);
            if (owner is { State: not (EntityState.Deleted or EntityState.Detached) })
                owner.Property("EntitlementPresent").CurrentValue = e.State == EntityState.Added;
        }
    }

    private void SyncCareerFlag()
    {
        foreach (var career in ChangeTracker.Entries<Wusool.Domain.Profiles.UserCareerProfile>().ToList())
        {
            if (career.State is not (EntityState.Added or EntityState.Deleted)) continue;
            var owner = ChangeTracker.Entries<Wusool.Domain.Profiles.UserProfile>()
                .FirstOrDefault(b => b.Entity.UserId == career.Entity.UserId);
            if (owner is { State: not (EntityState.Deleted or EntityState.Detached) })
                owner.Property("CareerPresent").CurrentValue = career.State == EntityState.Added;
        }
    }

    private void ProtectHistory()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries().Any(e => e.State is EntityState.Modified or EntityState.Deleted &&
            e.Entity is Wusool.Domain.Schema.Catalog.BranchReviewDecision
                or Wusool.Domain.Schema.Reviews.ReviewModerationEvent
                or Wusool.Domain.Schema.Communication.SupportCaseEvent
                or Wusool.Domain.Schema.Recruitment.RecruitmentApplicationEvent
                or Wusool.Domain.Schema.Recruitment.ExamEvent
                or Wusool.Domain.Schema.Recruitment.InterviewEvent
                or Wusool.Domain.Schema.Recruitment.JobOfferEvent
                or Wusool.Domain.Schema.Security.SecurityEvent))
            throw new InvalidOperationException("Source evidence and workflow history are append-only; append a new resolution/event instead.");
        foreach (var entry in ChangeTracker.Entries<Wusool.Domain.Schema.Billing.PaymentProviderEvent>())
            if (entry.State == EntityState.Deleted || entry.State == EntityState.Modified && entry.Properties.Any(p => p.IsModified && p.Metadata.Name != "ProcessedAt"))
                throw new InvalidOperationException("Payment event evidence is immutable; only processing time can advance.");
        SyncPresenceFlags();
        foreach (var entry in ChangeTracker.Entries<Wusool.Domain.Schema.IVersionedSchemaRecord>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            var now = DateTimeOffset.UtcNow;
            if (entry.State == EntityState.Added && entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
            if (entry.State == EntityState.Modified && entry.Property(x => x.CreatedAt).IsModified)
                throw new InvalidOperationException("Creation time is immutable.");
            entry.Entity.UpdatedAt = now;
            entry.Entity.Version = Guid.NewGuid();
        }
        if(ChangeTracker.Entries<Wusool.Domain.Bookings.BookingEvent>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))throw new InvalidOperationException("Booking history is append-only.");
        if(ChangeTracker.Entries().Any(e=>(e.Entity is Wusool.Domain.Communication.AuditEvent or Wusool.Domain.Billing.SubscriptionGrantHistory or Wusool.Domain.Catalog.OperatingSchedule or Wusool.Domain.Catalog.WeeklyHours or Wusool.Domain.Catalog.OperatingPeriod or Wusool.Domain.Catalog.SpecialHours or Wusool.Domain.Catalog.SpecialOperatingPeriod or Wusool.Domain.Catalog.ClosedDate)&&e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit and entitlement grant history are append-only.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {emailStaging?.Stage(this);ProtectHistory();return base.SaveChanges(acceptAllChangesOnSuccess);}
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken cancellationToken=default)
    {emailStaging?.Stage(this);ProtectHistory();return base.SaveChangesAsync(acceptAllChangesOnSuccess,cancellationToken);}
    protected override void OnConfiguring(DbContextOptionsBuilder builder)
    {
        builder.ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory, Consolidation136ModelCacheKeyFactory>();
        // Drops shared read caches (catalog, announcements, maintenance) as soon as related data is written.
        builder.AddInterceptors(DataChangeInterceptor.Instance);
    }
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        ConfigureBusinessModel(builder, Database.IsSqlServer());
        if (Uses136ExpandedModel || Uses136Compatibility || Uses136FinalModel) Consolidation136ExpandedModel.Configure(builder);
        if (Uses136Compatibility) Consolidation136Compatibility.Configure(builder);
        if (Uses136FinalModel)
        {
            builder.Entity<Wusool.Domain.Profiles.UserProfile>().Ignore(x=>x.Career);
            builder.Entity<Wusool.Domain.Bookings.Booking>().Ignore(x=>x.Proposal);
            builder.Entity<Wusool.Domain.Billing.Subscription>().Ignore(x=>x.Entitlements);
            foreach(var entity in builder.Model.GetEntityTypes().Where(e=>Consolidation136Compatibility.Sources.Contains(e.GetTableName())).ToArray())builder.Ignore(entity.ClrType);
            builder.Ignore<Microsoft.AspNetCore.Identity.IdentityPasskeyData>();
            builder.Ignore<Wusool.Domain.Schema.Catalog.CatalogTermRecord>(); builder.Ignore<Wusool.Domain.Schema.Bookings.AccommodationNeedRecord>(); builder.Ignore<Wusool.Domain.Communication.PersonalNotificationRecord>(); builder.Ignore<Wusool.Domain.Schema.Personalization.SavedItemRecord>(); builder.Ignore<Wusool.Domain.Schema.Catalog.LocalizedTextRecord>(); // their concrete types were ignored above
        }
    }
    // Shared only with the disconnected, non-runtime Phase A preparation assembly.
    public static void ConfigureBusinessModel(ModelBuilder builder, bool sqlServer)
    {
        // No external logins or role claims are used: these Identity tables were retired (migration RetireImportProvenanceAndUnusedIdentity).
        builder.Ignore<Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>>();
        builder.Ignore<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>();
        builder.ApplyConfigurationsFromAssembly(typeof(WusoolDbContext).Assembly);
        FullProjectSchema.Configure(builder, sqlServer);
        if (sqlServer) Consolidation136Compatibility.ConfigureLegacyOutput(builder);
    }
}
