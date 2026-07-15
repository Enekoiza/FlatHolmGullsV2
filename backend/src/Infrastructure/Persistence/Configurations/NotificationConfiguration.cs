namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notification");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(n => n.Type).HasColumnName("Type").HasColumnType("varchar(40)")
            .HasConversion<string>();
        builder.Property(n => n.MetalRing).HasColumnName("MetalRing").HasColumnType("varchar(20)");
        builder.Property(n => n.Ring).HasColumnName("Ring").HasColumnType("varchar(60)");
        builder.Property(n => n.SpotId).HasColumnName("SpotId");
        builder.Property(n => n.CreatedTs).HasColumnName("CreatedTs").HasColumnType("datetime(6)");

        builder.HasIndex(n => n.CreatedTs);
    }
}
