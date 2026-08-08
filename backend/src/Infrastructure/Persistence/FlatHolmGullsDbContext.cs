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

    public DbSet<Photo> Photos => Set<Photo>();

    public DbSet<EmailContact> EmailContacts => Set<EmailContact>();

    public DbSet<RingColour> RingColours => Set<RingColour>();

    public DbSet<Visitor> Visitors => Set<Visitor>();

    public DbSet<RingSubscriber> RingSubscribers => Set<RingSubscriber>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();

    public DbSet<AdminNotificationRecipient> AdminNotificationRecipients => Set<AdminNotificationRecipient>();

    public DbSet<EmailPreferenceToken> EmailPreferenceTokens => Set<EmailPreferenceToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public async Task LockBirdForUpdateAsync(string metalRing, CancellationToken cancellationToken)
    {
        await this.Birds
            .FromSqlInterpolated($"SELECT * FROM birdbto WHERE MetalRing = {metalRing} FOR UPDATE")
            .FirstAsync(cancellationToken);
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
