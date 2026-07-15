namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class NotificationReadConfiguration : IEntityTypeConfiguration<NotificationRead>
{
    public void Configure(EntityTypeBuilder<NotificationRead> builder)
    {
        builder.ToTable("notificationread");
        builder.HasKey(r => new { r.NotificationId, r.UserId });

        builder.Property(r => r.NotificationId).HasColumnName("NotificationId");
        builder.Property(r => r.UserId).HasColumnName("UserId").HasColumnType("varchar(255)");
        builder.Property(r => r.ReadTs).HasColumnName("ReadTs").HasColumnType("datetime(6)");
    }
}
