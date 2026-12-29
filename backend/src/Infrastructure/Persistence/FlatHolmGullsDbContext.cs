namespace Infrastructure.Persistence;

using Application.Abstractions;
using Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public sealed class FlatHolmGullsDbContext(DbContextOptions<FlatHolmGullsDbContext> options)
    : IdentityDbContext<IdentityUser>(options), IApplicationDbContext
{
    public DbSet<BirdBto> Birds => Set<BirdBto>();

    public DbSet<Spotlog> Spotlogs => Set<Spotlog>();

    public DbSet<DeletedSubmission> DeletedSubmissions => Set<DeletedSubmission>();

    public DbSet<Photo> Photos => Set<Photo>();

    public DbSet<EmailContact> EmailContacts => Set<EmailContact>();

    public DbSet<RingColour> RingColours => Set<RingColour>();

    public DbSet<Visitor> Visitors => Set<Visitor>();

    public DbSet<RingSubscriber> RingSubscribers => Set<RingSubscriber>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();

    public DbSet<AdminNotificationRecipient> AdminNotificationRecipients => Set<AdminNotificationRecipient>();

    public DbSet<EmailPreferenceToken> EmailPreferenceTokens => Set<EmailPreferenceToken>();

    public DbSet<NewsItem> News => Set<NewsItem>();

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<AccountToken> AccountTokens => Set<AccountToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public async Task LockBirdForUpdateAsync(string metalRing, CancellationToken cancellationToken)
    {
        // AsNoTracking is deliberate: if this bird is already tracked (the normal case —
        // callers resolve it before starting the transaction), EF's identity resolution would
        // otherwise hand back the pre-lock tracked instance untouched and silently discard the
        // freshly locked row's values — including Alive, which is exactly what callers need
        // after waiting on the lock. Explicitly merging the locked row onto the tracked
        // instance below is what makes this method actually deliver fresh values.
        var locked = await this.Birds
            .FromSqlInterpolated($"SELECT * FROM birdbto WHERE MetalRing = {metalRing} FOR UPDATE")
            .AsNoTracking()
            .FirstAsync(cancellationToken);

        var tracked = this.Birds.Local.FirstOrDefault(b => b.MetalRing == metalRing);
        if (tracked is not null)
        {
            this.Entry(tracked).CurrentValues.SetValues(locked);
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(FlatHolmGullsDbContext).Assembly);
        MapIdentityTables(builder);
    }

    private static void MapIdentityTables(ModelBuilder builder)
    {
        builder.Entity<IdentityUser>().ToTable("aspnetusers");
        builder.Entity<IdentityRole>().ToTable("aspnetroles");
        builder.Entity<IdentityUserRole<string>>().ToTable("aspnetuserroles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("aspnetuserclaims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("aspnetuserlogins");
        builder.Entity<IdentityUserToken<string>>().ToTable("aspnetusertokens");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("aspnetroleclaims");
    }
}
